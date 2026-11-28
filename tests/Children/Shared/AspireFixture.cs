using System.Text.Json;
using Xunit;

namespace Pirloverflow.SaaS.Children.Testing;

public sealed class AspireFixture : IAsyncLifetime
{
    private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromMinutes(5);
    private readonly string _instanceId = Guid.NewGuid().ToString("N");
    private string? _snapshotRoot;
    private AspireCli? _cli;
    private bool _ownsAppHost;

    public Uri ChildrenWebApiUri { get; private set; } = null!;

    public Uri ChildrenWebUri { get; private set; } = null!;

    public Uri? SantaClausWebApiUri { get; private set; }

    public Uri DatabaseProbeUri { get; private set; } = null!;

    public bool StreamingAdapterEnabled => AspireCli.IsStreamingAdapterTestEnabled;

    public Task InitializeAsync() => InitializeCoreAsync(expectMigrationFailure: false);

    public Task InitializeWithMigrationFailureAsync() =>
        InitializeCoreAsync(expectMigrationFailure: true);

    private async Task InitializeCoreAsync(bool expectMigrationFailure)
    {
        AspireCli.ValidateAzureTestEnvironment();
        var repositoryRoot = FindRepositoryRoot();
        _snapshotRoot = Path.Combine(Path.GetTempPath(), $"children-tests-{_instanceId}");
        Directory.CreateDirectory(_snapshotRoot);

        try
        {
            CopyBuildInputs(repositoryRoot, _snapshotRoot);
            var appHostPath = Path.Combine(
                _snapshotRoot,
                "src",
                "Pirloverflow.SaaS.AppHost",
                "apphost.cs");
            AddDatabaseProbe(appHostPath);
            if (expectMigrationFailure)
            {
                BreakMigration(appHostPath);
            }

            _cli = new AspireCli(_snapshotRoot, appHostPath);
            using var timeout = new CancellationTokenSource(ReadinessTimeout);

            foreach (var projectPath in new[]
            {
                Path.Combine(_snapshotRoot, "src", "Children", "Pirloverflow.SaaS.Children.WebApi", "Pirloverflow.SaaS.Children.WebApi.csproj"),
                Path.Combine(_snapshotRoot, "src", "Children", "Pirloverflow.SaaS.Children.Web", "Pirloverflow.SaaS.Children.Web.csproj"),
                Path.Combine(_snapshotRoot, "tests", "Children", "DatabaseProbe", "DatabaseProbe.csproj")
            })
            {
                await _cli.BuildProjectAsync(projectPath, timeout.Token);
            }

            if (StreamingAdapterEnabled)
            {
                await _cli.BuildProjectAsync(
                    Path.Combine(
                        _snapshotRoot,
                        "src",
                        "Children",
                        "Pirloverflow.SaaS.Children.StreamingAdapter",
                        "Pirloverflow.SaaS.Children.StreamingAdapter.csproj"),
                    timeout.Token);
            }

            await _cli.VerifyVersionAsync(timeout.Token);
            await _cli.VerifyAzureContextAsync(timeout.Token);
            _ownsAppHost = true;
            await _cli.StartAsync(timeout.Token);
            if (expectMigrationFailure)
            {
                if (!await _cli.WaitForFailureAsync("children-webapi", ReadinessTimeout, timeout.Token))
                {
                    throw new InvalidOperationException("The Web API unexpectedly started with an invalid migrations context.");
                }

                using var description = JsonDocument.Parse(await _cli.DescribeAsync(timeout.Token));
                if (!(HasResourceState(description.RootElement, "children-migrations", "Exited")
                        || HasResourceState(description.RootElement, "children-migrations", "FailedToStart"))
                    || !HasResourceState(description.RootElement, "children-webapi", "FailedToStart"))
                {
                    throw new InvalidOperationException("The invalid migrations context did not block Web API readiness.");
                }

                return;
            }

            await WaitForResourceAsync("children-webapi", timeout.Token);
            await WaitForResourceAsync("children-web", timeout.Token);
            await WaitForResourceAsync("children-test-probe", timeout.Token);
            if (AspireCli.IsSantaClausLiveIntegrationEnabled)
            {
                await WaitForResourceAsync("santaclaus-webapi", timeout.Token);
            }

            if (StreamingAdapterEnabled)
            {
                await WaitForResourceAsync("children-streaming-adapter", timeout.Token);
            }

            await RefreshEndpointsAsync(timeout.Token);
        }
        catch (Exception initializationException)
        {
            try
            {
                await DisposeAsync();
            }
            catch (Exception cleanupException)
            {
                throw new AggregateException(
                    "Aspire fixture initialization failed and cleanup also failed.",
                    initializationException,
                    cleanupException);
            }

            throw;
        }
    }

    public async Task DisposeAsync()
    {
        if (_ownsAppHost && _cli is not null)
        {
            await _cli.StopAsync(CancellationToken.None);
            _ownsAppHost = false;
        }

        if (_snapshotRoot is { } snapshotRoot && Directory.Exists(snapshotRoot))
        {
            const int maximumAttempts = 60;
            for (var attempt = 0; ; attempt++)
            {
                try
                {
                    Directory.Delete(snapshotRoot, recursive: true);
                    _snapshotRoot = null;
                    break;
                }
                catch (IOException) when (attempt < maximumAttempts - 1)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500));
                }
                catch (UnauthorizedAccessException) when (attempt < maximumAttempts - 1)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500));
                }
            }
        }
    }

    public async Task RestartAsync()
    {
        if (!_ownsAppHost || _cli is null)
        {
            throw new InvalidOperationException("The fixture does not own a running Web API host.");
        }

        using var timeout = new CancellationTokenSource(ReadinessTimeout);
        await _cli.ExecuteResourceCommandAsync("children-webapi", "stop", timeout.Token);
        await _cli.ExecuteResourceCommandAsync("children-webapi", "start", timeout.Token);
        await WaitForResourceAsync("children-webapi", timeout.Token);
        await RefreshEndpointsAsync(timeout.Token);
    }

    public async Task RestartStreamingAdapterAsync()
    {
        if (!StreamingAdapterEnabled || !_ownsAppHost || _cli is null)
        {
            throw new InvalidOperationException("The fixture does not own a running streaming adapter.");
        }

        using var timeout = new CancellationTokenSource(ReadinessTimeout);
        await _cli.ExecuteResourceCommandAsync("children-streaming-adapter", "stop", timeout.Token);
        await _cli.ExecuteResourceCommandAsync("children-streaming-adapter", "start", timeout.Token);
        await WaitForResourceAsync("children-streaming-adapter", timeout.Token);
    }

    public async Task WaitForResourceAsync(string resourceName, CancellationToken cancellationToken = default)
    {
        await _cli!.WaitAsync(resourceName, ReadinessTimeout, cancellationToken);
    }

    private async Task RefreshEndpointsAsync(CancellationToken cancellationToken)
    {
        using var description = JsonDocument.Parse(await _cli!.DescribeAsync(cancellationToken));
        var includeSantaClaus = AspireCli.IsSantaClausLiveIntegrationEnabled;
        if (!includeSantaClaus && ContainsSantaClausResource(description.RootElement))
        {
            throw new InvalidOperationException("The Children test AppHost must not include SantaClaus hosts.");
        }

        ChildrenWebApiUri = FindResourceEndpoint(description.RootElement, "children-webapi");
        ChildrenWebUri = FindResourceEndpoint(description.RootElement, "children-web");
        DatabaseProbeUri = FindResourceEndpoint(description.RootElement, "children-test-probe");
        if (includeSantaClaus)
        {
            SantaClausWebApiUri = FindResourceEndpoint(description.RootElement, "santaclaus-webapi");
        }
    }

    public async Task<string> DescribeAsync(CancellationToken cancellationToken = default) =>
        await _cli!.DescribeAsync(cancellationToken);

    public Task StopResourceAsync(string resourceName, CancellationToken cancellationToken = default) =>
        _cli!.ExecuteResourceCommandAsync(resourceName, "stop", cancellationToken);

    public Task StartResourceAsync(string resourceName, CancellationToken cancellationToken = default) =>
        _cli!.ExecuteResourceCommandAsync(resourceName, "start", cancellationToken);

    private static Uri FindResourceEndpoint(JsonElement document, string resourceName)
    {
        if (!document.TryGetProperty("resources", out var resources)
            || resources.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("Aspire describe did not return a resources array.");
        }

        foreach (var resource in resources.EnumerateArray())
        {
            if (!HasResourceName(resource, resourceName)
                || !resource.TryGetProperty("urls", out var urls)
                || urls.ValueKind != JsonValueKind.Array)
            {
                continue;
            }

            foreach (var item in urls.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object
                    || item.TryGetProperty("isInternal", out var isInternal)
                    && isInternal.ValueKind == JsonValueKind.True
                    || !item.TryGetProperty("url", out var url)
                    || url.ValueKind != JsonValueKind.String
                    || !Uri.TryCreate(url.GetString(), UriKind.Absolute, out var endpoint)
                    || endpoint.Scheme != Uri.UriSchemeHttp && endpoint.Scheme != Uri.UriSchemeHttps)
                {
                    continue;
                }

                return endpoint;
            }
        }

        throw new InvalidOperationException($"Aspire did not report an external HTTP endpoint for '{resourceName}'.");
    }

    private static bool HasResourceName(JsonElement resource, string expectedName) =>
        resource.ValueKind == JsonValueKind.Object
        && resource.EnumerateObject().Any(property =>
            (property.Name == "name" || property.Name == "displayName")
            && property.Value.ValueKind == JsonValueKind.String
            && property.Value.GetString() == expectedName);

    private static bool ContainsSantaClausResource(JsonElement document) =>
        document.TryGetProperty("resources", out var resources)
        && resources.ValueKind == JsonValueKind.Array
        && resources.EnumerateArray().Any(resource =>
            resource.ValueKind == JsonValueKind.Object
            && resource.EnumerateObject().Any(property =>
                (property.Name is "name" or "displayName")
                && property.Value.ValueKind == JsonValueKind.String
                && property.Value.GetString() is { } name
                && name.StartsWith("santaclaus-", StringComparison.OrdinalIgnoreCase)));

    private static bool HasResourceState(JsonElement document, string resourceName, string expectedState) =>
        document.TryGetProperty("resources", out var resources)
        && resources.ValueKind == JsonValueKind.Array
        && resources.EnumerateArray().Any(resource =>
            HasResourceName(resource, resourceName)
            && resource.TryGetProperty("state", out var state)
            && state.ValueKind == JsonValueKind.String
            && state.GetString() == expectedState);

    private static void BreakMigration(string appHostPath)
    {
        const string contextName = "Pirloverflow.SaaS.Children.Infrastructure.ChildrenDbContext";
        const string invalidContextName = "Pirloverflow.SaaS.Children.Infrastructure.MissingDbContext";
        var source = File.ReadAllText(appHostPath);
        if (!source.Contains(contextName, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The configured migrations context was not found in the AppHost.");
        }

        File.WriteAllText(appHostPath, source.Replace(contextName, invalidContextName, StringComparison.Ordinal));
    }

    private static void AddDatabaseProbe(string appHostPath)
    {
        const string marker = "builder.Build().Run();";
        const string addition = """
            var childrenTestProbeSqlConnection = builder.AddConnectionString("ChildrenTestProbe");

            builder.AddCSharpApp(
                    "children-test-probe",
                @"..\..\tests\Children\DatabaseProbe\DatabaseProbe.csproj")
                .WithReference(childrenTestProbeSqlConnection, "SqlServer")
                .WaitForCompletion(childrenMigrations)
                .WithHttpEndpoint()
                .WithExternalHttpEndpoints();

            builder.Build().Run();
            """;

        var source = File.ReadAllText(appHostPath);
        if (!source.Contains(marker, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The AppHost build marker was not found.");
        }

        File.WriteAllText(appHostPath, source.Replace(marker, addition, StringComparison.Ordinal));
    }

    private static void CopyBuildInputs(string repositoryRoot, string snapshotRoot)
    {
        CopyDirectory(
            Path.Combine(repositoryRoot, "src"),
            Path.Combine(snapshotRoot, "src"));
        CopyDirectory(
            Path.Combine(repositoryRoot, "tests", "Children", "DatabaseProbe"),
            Path.Combine(snapshotRoot, "tests", "Children", "DatabaseProbe"));

        foreach (var relativePath in new[] { "global.json", Path.Combine(".config", "dotnet-tools.json") })
        {
            var source = Path.Combine(repositoryRoot, relativePath);
            if (!File.Exists(source))
            {
                throw new FileNotFoundException($"Required build input '{relativePath}' was not found.", source);
            }

            var target = Path.Combine(snapshotRoot, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target);
        }

        foreach (var source in Directory.EnumerateFiles(repositoryRoot, "Directory.*", SearchOption.TopDirectoryOnly)
                     .Where(path => Path.GetExtension(path) is ".props" or ".targets"))
        {
            File.Copy(source, Path.Combine(snapshotRoot, Path.GetFileName(source)));
        }
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(source, directory);
            if (relativePath.Split(Path.DirectorySeparatorChar)
                .Any(segment => segment is "bin" or "obj" or ".aspire" or "secrets"))
            {
                continue;
            }

            Directory.CreateDirectory(Path.Combine(destination, relativePath));
        }

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relativePath = Path.GetRelativePath(source, file);
            var segments = relativePath.Split(Path.DirectorySeparatorChar);
            var fileName = Path.GetFileName(file);
            if (segments.Any(segment => segment is "bin" or "obj" or ".aspire" or "secrets")
                || fileName.Equals("appsettings.json", StringComparison.OrdinalIgnoreCase)
                || fileName.StartsWith("appsettings.", StringComparison.OrdinalIgnoreCase)
                || fileName.StartsWith(".env", StringComparison.OrdinalIgnoreCase)
                || fileName.Contains("secret", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".user", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".secrets.json", StringComparison.OrdinalIgnoreCase)
                || fileName.EndsWith(".log", StringComparison.OrdinalIgnoreCase)
                || Path.GetExtension(fileName) is ".pfx" or ".p12" or ".pem" or ".key" or ".crt")
            {
                continue;
            }

            var target = Path.Combine(destination, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Pirloverflow.SaaS.slnx"))
                && Directory.Exists(Path.Combine(directory.FullName, "src", "Pirloverflow.SaaS.AppHost")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository root for the Aspire test fixture.");
    }
}
