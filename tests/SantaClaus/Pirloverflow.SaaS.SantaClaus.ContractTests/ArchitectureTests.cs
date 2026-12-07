using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Pirloverflow.SaaS.SantaClaus.ContractTests;

public sealed class ArchitectureTests
{
    private static readonly string Root = FindRepositoryRoot();

    [Fact]
    public void Project_references_follow_the_SantaClaus_module_matrix()
    {
        var expected = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            ["SantaClaus.Web"] = ["SantaClaus.Contracts", "ServiceDefaults"],
            ["SantaClaus.WebApi"] = ["SantaClaus.Application", "SantaClaus.Infrastructure", "SantaClaus.Contracts", "Children.MufloneIntegrationEvents", "ServiceDefaults"],
            ["SantaClaus.Contracts"] = [],
            ["SantaClaus.Domain"] = [],
            ["SantaClaus.Application"] = ["SantaClaus.Domain", "SantaClaus.IntegrationEvents"],
            ["SantaClaus.Infrastructure"] = ["SantaClaus.Application", "SantaClaus.Domain", "Children.IntegrationEvents", "SantaClaus.IntegrationEvents"],
            ["SantaClaus.IntegrationEvents"] = [],
            ["Children.Infrastructure"] = ["Children.Application", "Children.Domain", "Children.IntegrationEvents", "Children.MufloneIntegrationEvents"],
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
    public void Azure_transport_package_is_owned_by_santaclaus_infrastructure()
    {
        var infrastructurePackages = LoadProject(ProjectPath("SantaClaus.Infrastructure"))
            .Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => (string?)element.Attribute("Include"))
            .OfType<string>();
        var webApiPackages = LoadProject(ProjectPath("SantaClaus.WebApi"))
            .Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => (string?)element.Attribute("Include"))
            .OfType<string>();

        Assert.Contains("Muflone.Transport.Azure", infrastructurePackages);
        Assert.DoesNotContain("Muflone.Transport.Azure", webApiPackages);
    }

    [Fact]
    public void Domain_contracts_and_module_implementations_do_not_cross_boundaries()
    {
        var domain = LoadProject(ProjectPath("SantaClaus.Domain"));
        var packages = domain.Descendants()
            .Where(element => element.Name.LocalName == "PackageReference")
            .Select(element => (string?)element.Attribute("Include"))
            .OfType<string>()
            .ToArray();
        Assert.Equal(["Muflone"], packages);

        foreach (var project in new[] { "SantaClaus.Contracts", "SantaClaus.IntegrationEvents" })
        {
            Assert.DoesNotContain(LoadProject(ProjectPath(project)).Descendants(), element =>
                element.Name.LocalName is "ProjectReference" or "PackageReference");
        }

        var santaProjects = Directory.EnumerateFiles(
            Path.Combine(Root, "src", "SantaClaus"), "*.csproj", SearchOption.AllDirectories);
        foreach (var project in santaProjects)
        {
            Assert.DoesNotContain("Children\\Pirloverflow.SaaS.Children.", File.ReadAllText(project), StringComparison.Ordinal);
        }

        var childrenProjects = Directory.EnumerateFiles(
            Path.Combine(Root, "src", "Children"), "*.csproj", SearchOption.AllDirectories);
        foreach (var project in childrenProjects)
        {
            Assert.DoesNotContain("SantaClaus\\Pirloverflow.SaaS.SantaClaus.", File.ReadAllText(project), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Persistence_is_sql_server_only_and_migrations_has_no_inverse_reference()
    {
        var projectFiles = Directory.EnumerateFiles(
            Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories);
        var projectText = string.Join(Environment.NewLine, projectFiles.Select(File.ReadAllText));
        foreach (var forbidden in new[]
                 {
                     "Microsoft.EntityFrameworkCore.InMemory",
                     "Microsoft.EntityFrameworkCore.Sqlite",
                     "Microsoft.Data.Sqlite",
                     "Npgsql",
                     "MySql",
                     "MongoDB",
                     "Dapper"
                 })
        {
            Assert.DoesNotContain(forbidden, projectText, StringComparison.OrdinalIgnoreCase);
        }

        var migrations = File.ReadAllText(ProjectPath("Migrations"));
        Assert.Contains("Children.Infrastructure", migrations, StringComparison.Ordinal);
        Assert.Contains("SantaClaus.Infrastructure", migrations, StringComparison.Ordinal);
        Assert.DoesNotContain("Pirloverflow.SaaS.Migrations", File.ReadAllText(ProjectPath("SantaClaus.Infrastructure")), StringComparison.Ordinal);
        Assert.DoesNotContain("Pirloverflow.SaaS.Migrations", File.ReadAllText(ProjectPath("Children.Infrastructure")), StringComparison.Ordinal);
    }

    [Fact]
    public void AppHost_starts_santaclaus_webapi_automatically()
    {
        var appHost = File.ReadAllText(Path.Combine(Root, "src", "Pirloverflow.SaaS.AppHost", "apphost.cs"));
        Assert.Equal(3, Regex.Matches(appHost, "AddCSharpApp\\(").Count);
        Assert.Contains("var santaClausWebApi = builder.AddCSharpApp(", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain(".WithExplicitStart()", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain(".AddDatabase(", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain(".AsExisting(", appHost, StringComparison.Ordinal);
        Assert.Contains("builder.AddConnectionString(\"SqlServer\")", appHost, StringComparison.Ordinal);
        Assert.Contains("SantaClaus:Intake:Transport", appHost, StringComparison.Ordinal);
        Assert.Contains("\"MufloneServiceBus\"", appHost, StringComparison.Ordinal);
        Assert.Contains("\"santaclaus-webapi\"", appHost, StringComparison.Ordinal);
        Assert.Contains("Muflone__ServiceBus__ConnectionString", appHost, StringComparison.Ordinal);
        Assert.Contains("Muflone__ServiceBus__ClientId", appHost, StringComparison.Ordinal);
        Assert.DoesNotContain("santaMigrations", appHost, StringComparison.Ordinal);
    }

    private static string[] GetProjectReferences(string path) =>
        LoadProject(path)
            .Descendants()
            .Where(element => element.Name.LocalName == "ProjectReference")
            .Select(element => (string?)element.Attribute("Include"))
            .Where(include => include is not null)
            .Select(include => NormalizeProjectName(Path.GetFileNameWithoutExtension(include!)))
            .ToArray();

    private static string NormalizeProjectName(string name) =>
        name.StartsWith("Pirloverflow.SaaS.", StringComparison.Ordinal)
            ? name["Pirloverflow.SaaS.".Length..]
            : name;

    private static XDocument LoadProject(string path) => XDocument.Load(path);

    private static string ProjectPath(string project)
    {
        var relativePath = project switch
        {
            "SantaClaus.Web" => @"src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Web\Pirloverflow.SaaS.SantaClaus.Web.csproj",
            "SantaClaus.WebApi" => @"src\SantaClaus\Pirloverflow.SaaS.SantaClaus.WebApi\Pirloverflow.SaaS.SantaClaus.WebApi.csproj",
            "SantaClaus.Contracts" => @"src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Contracts\Pirloverflow.SaaS.SantaClaus.Contracts.csproj",
            "SantaClaus.Domain" => @"src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Domain\Pirloverflow.SaaS.SantaClaus.Domain.csproj",
            "SantaClaus.Application" => @"src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Application\Pirloverflow.SaaS.SantaClaus.Application.csproj",
            "SantaClaus.Infrastructure" => @"src\SantaClaus\Pirloverflow.SaaS.SantaClaus.Infrastructure\Pirloverflow.SaaS.SantaClaus.Infrastructure.csproj",
            "SantaClaus.IntegrationEvents" => @"src\Contracts\Pirloverflow.SaaS.SantaClaus.IntegrationEvents\Pirloverflow.SaaS.SantaClaus.IntegrationEvents.csproj",
            "Children.Infrastructure" => @"src\Children\Pirloverflow.SaaS.Children.Infrastructure\Pirloverflow.SaaS.Children.Infrastructure.csproj",
            "Migrations" => @"src\Pirloverflow.SaaS.Migrations\Pirloverflow.SaaS.Migrations.csproj",
            "ServiceDefaults" => @"src\Pirloverflow.SaaS.ServiceDefaults\Pirloverflow.SaaS.ServiceDefaults.csproj",
            _ => throw new ArgumentOutOfRangeException(nameof(project), project, "Unknown project.")
        };

        return Path.Combine(Root, relativePath);
    }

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
