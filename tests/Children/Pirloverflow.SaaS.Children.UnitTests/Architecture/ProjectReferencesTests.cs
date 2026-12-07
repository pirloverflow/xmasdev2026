using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Pirloverflow.SaaS.Children.UnitTests.Architecture;

public sealed class ProjectReferencesTests
{
    private static readonly string Root = FindRepositoryRoot();

    [Fact]
    public void ProjectReferences_follow_the_children_module_matrix()
    {
        var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["Children.Web"] = ["Children.Contracts", "ServiceDefaults"],
            ["Children.WebApi"] = ["Children.Application", "Children.Infrastructure", "Children.Contracts", "Migrations", "ServiceDefaults"],
            ["Children.Contracts"] = [],
            ["Children.Domain"] = [],
            ["Children.Application"] = ["Children.Domain", "Children.Contracts"],
            ["Children.Infrastructure"] = ["Children.Application", "Children.Domain", "Children.IntegrationEvents", "Children.MufloneIntegrationEvents"],
            ["Children.StreamingAdapter"] = ["Children.Infrastructure", "ServiceDefaults"],
            ["Children.IntegrationEvents"] = [],
            ["Children.MufloneIntegrationEvents"] = ["Children.IntegrationEvents"],
            ["Migrations"] = ["Children.Infrastructure", "SantaClaus.Infrastructure"],
            ["ServiceDefaults"] = []
        };

        foreach (var (project, references) in expected)
        {
            Assert.Equal(
                references.Order(StringComparer.Ordinal),
                GetProjectReferences(ProjectPath(project)).Order(StringComparer.Ordinal));
        }
    }

    [Fact]
    public void Domain_and_public_contracts_have_no_infrastructure_dependencies()
    {
        var domain = LoadProject(ProjectPath("Children.Domain"));
        var packageNames = domain.Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => (string?)element.Attribute("Include"))
        .OfType<string>()
        .ToArray();

        Assert.Equal(["Muflone"], packageNames);
        Assert.DoesNotContain("Microsoft.EntityFrameworkCore", packageNames);
        Assert.DoesNotContain("Microsoft.Data.SqlClient", packageNames);
        Assert.DoesNotContain(packageNames, packageName =>
            packageName.StartsWith("Microsoft.Agents.AI", StringComparison.Ordinal)
            || packageName.StartsWith("Azure.AI.", StringComparison.Ordinal)
            || packageName.StartsWith("Azure.Messaging.", StringComparison.Ordinal)
            || packageName.StartsWith("Azure.Storage.", StringComparison.Ordinal));

        foreach (var project in new[] { "Children.Contracts", "Children.IntegrationEvents" })
        {
            var document = LoadProject(ProjectPath(project));
            Assert.DoesNotContain(document.Descendants(), element =>
                element.Name.LocalName is "ProjectReference" or "PackageReference");
        }
    }

    [Fact]
    public void Children_persistence_uses_Muflone_bootstrap_and_central_migrations_for_other_contexts()
    {
        var childrenSource = Path.Combine(Root, "src", "Children");
        var contextDeclarations = Directory.EnumerateFiles(childrenSource, "*.cs", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .SelectMany(path => Regex.Matches(
                    File.ReadAllText(path),
                    @"\bclass\s+(\w+)[^{;]*:\s*(?:DbContext|EventStoreContext)\b")
                .Select(match => (Path: path, Type: match.Groups[1].Value)))
            .ToArray();

        var context = Assert.Single(contextDeclarations);
        Assert.Equal("ChildrenDbContext", context.Type);
        Assert.Equal(
            Path.Combine(childrenSource, "Pirloverflow.SaaS.Children.Infrastructure", "ChildrenDbContext.cs"),
            context.Path);

        var infrastructureHelper = File.ReadAllText(Path.Combine(
            childrenSource,
            "Pirloverflow.SaaS.Children.Infrastructure",
            "InfrastructureHelper.cs"));
        Assert.Contains("AddEventstoreSqlPersistence(configuration, ensureSchema: true)", infrastructureHelper, StringComparison.Ordinal);
        Assert.DoesNotContain("AddDbContextFactory<ChildrenDbContext>", infrastructureHelper, StringComparison.Ordinal);

        var migrationFactory = File.ReadAllText(Path.Combine(
            Root,
            "src",
            "Pirloverflow.SaaS.Migrations",
            "DesignTime",
            "ChildrenMigrationContextFactory.cs"));
        Assert.Contains(".MigrationsAssembly(\"Pirloverflow.SaaS.Migrations\")", migrationFactory, StringComparison.Ordinal);
        Assert.Contains(
            Path.GetFullPath(ProjectPath("Children.Infrastructure")),
            GetProjectReferences(ProjectPath("Migrations"))
                .Select(reference => Path.GetFullPath(ProjectPath(reference))),
            StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void Build_props_pin_the_framework_and_centralize_package_versions()
    {
        var sourceProps = LoadProject(Path.Combine(Root, "src", "Directory.Build.props"));
        Assert.Equal("net11.0", PropertyValue(sourceProps, "TargetFramework"));
        Assert.Equal("enable", PropertyValue(sourceProps, "Nullable"));
        Assert.Equal("enable", PropertyValue(sourceProps, "ImplicitUsings"));

        var packageProps = LoadProject(Path.Combine(Root, "src", "Directory.Packages.props"));
        Assert.Equal("true", PropertyValue(packageProps, "ManagePackageVersionsCentrally"));

        var testProps = LoadProject(Path.Combine(Root, "tests", "Directory.Build.props"));
        Assert.Contains(testProps.Descendants(), element =>
            element.Name.LocalName == "Import"
            && ((string?)element.Attribute("Project"))?.Contains(
                @"..\src\Directory.Build.props",
                StringComparison.OrdinalIgnoreCase) == true);

        var projectFiles = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Path.Combine(Root, "tests"), "*.csproj", SearchOption.AllDirectories))
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase));
        foreach (var projectFile in projectFiles)
        {
            Assert.DoesNotContain(LoadProject(projectFile).Descendants(), element =>
                element.Name.LocalName == "PackageReference" && element.Attribute("Version") is not null);
        }
    }

    [Fact]
    public void Persistence_and_host_configuration_do_not_cross_module_or_orm_boundaries()
    {
        var projectFiles = Directory.EnumerateFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var projectText = string.Join(Environment.NewLine, projectFiles.Select(File.ReadAllText));

        Assert.DoesNotContain(projectFiles, path =>
        {
            var references = GetProjectReferences(path);
            return path.Contains($"{Path.DirectorySeparatorChar}Children{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                    && references.Any(reference => reference.StartsWith("SantaClaus.", StringComparison.Ordinal))
                || path.Contains($"{Path.DirectorySeparatorChar}SantaClaus{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                    && references.Any(reference =>
                        reference.StartsWith("Children.", StringComparison.Ordinal)
                        && reference != "Children.IntegrationEvents");
        });
        var forbiddenProviders = new[]
        {
            "Dapper",
            "NHibernate",
            "Microsoft.EntityFrameworkCore.InMemory",
            "Microsoft.EntityFrameworkCore.Sqlite",
            "Microsoft.Data.Sqlite",
            "Npgsql",
            "MySql",
            "Oracle",
            "MongoDB",
        };
        foreach (var provider in forbiddenProviders)
        {
            Assert.DoesNotContain(provider, projectText, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain("EventStore", File.ReadAllText(ProjectPath("Migrations")), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Pirloverflow.SaaS.Migrations", File.ReadAllText(ProjectPath("Children.Infrastructure")), StringComparison.OrdinalIgnoreCase);

        var infrastructureProject = LoadProject(ProjectPath("Children.Infrastructure"));
        Assert.Contains(infrastructureProject.Descendants(), element =>
            element.Name.LocalName == "PackageReference"
            && (string?)element.Attribute("Include") == "Muflone.Persistence.Sql");

        var migrationsDirectory = Path.Combine(Root, "src", "Pirloverflow.SaaS.Migrations");
        foreach (var migrationFile in Directory.EnumerateFiles(migrationsDirectory, "*.cs", SearchOption.AllDirectories)
                     .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
                     .Where(path => !path.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)))
        {
            Assert.DoesNotContain("EventStoreContext", File.ReadAllText(migrationFile), StringComparison.OrdinalIgnoreCase);
        }

        var appHostPath = Path.Combine(Root, "src", "Pirloverflow.SaaS.AppHost", "apphost.cs");
        Assert.Equal(5, Regex.Matches(File.ReadAllText(appHostPath), "AddCSharpApp\\(").Count);
        Assert.DoesNotContain("AddProject(", File.ReadAllText(appHostPath), StringComparison.Ordinal);
    }

    [Fact]
    public void Messaging_dependencies_match_the_ces_architecture()
    {
        var application = File.ReadAllText(Path.Combine(
            Root,
            "src",
            "Children",
            "Pirloverflow.SaaS.Children.Application",
            "SubmitLetter",
            "SubmitLetterHandler.cs"));
        var infrastructure = File.ReadAllText(Path.Combine(
            Root,
            "src",
            "Children",
            "Pirloverflow.SaaS.Children.Infrastructure",
            "InfrastructureHelper.cs"));
        var webApi = File.ReadAllText(Path.Combine(
            Root,
            "src",
            "Children",
            "Pirloverflow.SaaS.Children.WebApi",
            "Program.cs"));

        Assert.Contains("RegisterLetterCommand", application, StringComparison.Ordinal);
        Assert.Contains("registerLetterHandler.HandleAsync(command", application, StringComparison.Ordinal);
        Assert.Contains("AddEventstoreSqlPersistence(configuration, ensureSchema: true)", infrastructure, StringComparison.Ordinal);
        Assert.DoesNotContain("AddChildrenAnalysis", webApi, StringComparison.Ordinal);
    }

    [Fact]
    public void AppHost_binds_external_sql_connections_without_modeling_azure_sql_resources()
    {
        var appHostPath = Path.Combine(Root, "src", "Pirloverflow.SaaS.AppHost", "apphost.cs");
        var appHost = File.ReadAllText(appHostPath);
        var packageProps = File.ReadAllText(Path.Combine(Root, "src", "Directory.Packages.props"));

        Assert.Contains("builder.AddConnectionString(\"SqlServer\")", appHost, StringComparison.Ordinal);
        Assert.Contains("builder.AddConnectionString(\"SqlServerMigrations\")", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithEnvironment(\"Muflone__SqlStore__ConnectionString\", runtimeSqlConnection)", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithReference(migrationsSqlConnection, \"SqlServer\")", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithEnvironment(\"Muflone__EventHub__EventHubConnectionString\", domainEventHubConnection)", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithEnvironment(\"Muflone__EventHub__BlobStorageConnectionString\", domainCheckpointConnection)", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithEnvironment(\"Muflone__SqlStore__SnapshotSize\", mufloneSnapshotSize)", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithEnvironment(\"Muflone__EventHub__EventHubName\", mufloneEventHubName)", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithEnvironment(\"Muflone__EventHub__EventHubConsumerGroup\", mufloneEventHubConsumerGroup)", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithEnvironment(\"Muflone__EventHub__BlobStorageContainerName\", mufloneBlobContainerName)", appHost, StringComparison.Ordinal);
        Assert.Contains("\"childrenAnalysisApiKey\", \"Children:Analysis:ApiKey\", secret: true", appHost, StringComparison.Ordinal);
        Assert.Contains(".WithEnvironment(\"Children__Analysis__ApiKey\", analysisApiKey)", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("children-migrations", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("Pirloverflow.SaaS.CesBootstrap.csproj", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("CES_MASTER_KEY_PASSWORD", appHost, StringComparison.Ordinal);
        Assert.Contains(".WaitForCompletion(santaMigrations)", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("Pirloverflow.SaaS.Children.Infrastructure.ChildrenDbContext", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("AddAzureSqlServer", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("AsExisting", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("AddDatabase(", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("existingSqlServerName", appHost, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("existingSqlServerResourceGroup", appHost, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("Aspire.Hosting.Azure.Sql", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("Aspire.Hosting.Azure.Sql", packageProps, StringComparison.Ordinal);

        var webStart = appHost.IndexOf(
            "builder.AddCSharpApp(\r\n        \"children-web\"",
            StringComparison.Ordinal);
        if (webStart < 0)
        {
            webStart = appHost.IndexOf(
                "builder.AddCSharpApp(\n        \"children-web\"",
                StringComparison.Ordinal);
        }

        Assert.True(webStart >= 0);
        var webEnd = appHost.IndexOf(".WithReference(childrenWebApi);", webStart, StringComparison.Ordinal);
        Assert.True(webEnd > webStart);
        var webBlock = appHost[webStart..webEnd];
        Assert.DoesNotContain("runtimeSqlConnection", webBlock, StringComparison.Ordinal);
        Assert.DoesNotContain("migrationsSqlConnection", webBlock, StringComparison.Ordinal);
        Assert.DoesNotContain("childrenLetters", webBlock, StringComparison.Ordinal);
        Assert.DoesNotContain("EventHubsNamespace", webBlock, StringComparison.Ordinal);
        Assert.DoesNotContain("Replay", webBlock, StringComparison.Ordinal);
    }

    private static string[] GetProjectReferences(string projectPath) =>
        LoadProject(projectPath)
            .Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .Where(include => include is not null)
            .Select(include => NormalizeProjectName(Path.GetFileNameWithoutExtension(include!)))
            .ToArray();

    private static string NormalizeProjectName(string projectName) =>
        projectName.StartsWith("Pirloverflow.SaaS.", StringComparison.Ordinal)
            ? projectName["Pirloverflow.SaaS.".Length..]
            : projectName;

    private static string ProjectPath(string project)
    {
        var path = project switch
        {
            "Children.Web" => @"src\Children\Pirloverflow.SaaS.Children.Web\Pirloverflow.SaaS.Children.Web.csproj",
            "Children.WebApi" => @"src\Children\Pirloverflow.SaaS.Children.WebApi\Pirloverflow.SaaS.Children.WebApi.csproj",
            "Children.Contracts" => @"src\Children\Pirloverflow.SaaS.Children.Contracts\Pirloverflow.SaaS.Children.Contracts.csproj",
            "Children.Domain" => @"src\Children\Pirloverflow.SaaS.Children.Domain\Pirloverflow.SaaS.Children.Domain.csproj",
            "Children.Application" => @"src\Children\Pirloverflow.SaaS.Children.Application\Pirloverflow.SaaS.Children.Application.csproj",
            "Children.Infrastructure" => @"src\Children\Pirloverflow.SaaS.Children.Infrastructure\Pirloverflow.SaaS.Children.Infrastructure.csproj",
            "Children.StreamingAdapter" => @"src\Children\Pirloverflow.SaaS.Children.StreamingAdapter\Pirloverflow.SaaS.Children.StreamingAdapter.csproj",
            "Children.IntegrationEvents" => @"src\Contracts\Pirloverflow.SaaS.Children.IntegrationEvents\Pirloverflow.SaaS.Children.IntegrationEvents.csproj",
            "Children.MufloneIntegrationEvents" => @"src\Contracts\Pirloverflow.SaaS.Children.MufloneIntegrationEvents\Pirloverflow.SaaS.Children.MufloneIntegrationEvents.csproj",
            "Migrations" => @"src\Pirloverflow.SaaS.Migrations\Pirloverflow.SaaS.Migrations.csproj",
            "ServiceDefaults" => @"src\Pirloverflow.SaaS.ServiceDefaults\Pirloverflow.SaaS.ServiceDefaults.csproj",
            _ => throw new ArgumentOutOfRangeException(nameof(project), project, "Unknown project.")
        };

        return Path.Combine(Root, path);
    }

    private static XDocument LoadProject(string path) => XDocument.Load(path);

    private static string? PropertyValue(XDocument document, string name) =>
        document.Descendants().FirstOrDefault(element => element.Name.LocalName == name)?.Value;

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Pirloverflow.SaaS.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate Pirloverflow.SaaS.slnx from the test output directory.");
    }
}
