using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace Pirloverflow.SaaS.Children.Testing;

public sealed class AspireFixture : IAsyncLifetime
{
    private static readonly TimeSpan ReadinessTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private readonly string _instanceId = Guid.NewGuid().ToString("N");
    private string? _snapshotRoot;
    private AspireCli? _cli;
    private bool _ownsAppHost;

    public Uri ChildrenWebApiUri { get; private set; } = null!;

    public Uri ChildrenWebUri { get; private set; } = null!;

    public Uri? SantaClausWebApiUri { get; private set; }

    public string SqlVolumeName => $"children-test-{_instanceId}";

    public async Task InitializeAsync()
    {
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
            IsolateSqlVolume(appHostPath);
            _cli = new AspireCli(_snapshotRoot, appHostPath);
            using var timeout = new CancellationTokenSource(ReadinessTimeout);

            await _cli.VerifyVersionAsync(timeout.Token);
            _ownsAppHost = true;
            await _cli.StartAsync(timeout.Token);
            ChildrenWebApiUri = await WaitForResourceAsync("children-webapi", timeout.Token);
            ChildrenWebUri = await WaitForResourceAsync("children-web", timeout.Token);
            if (string.Equals(
                    Environment.GetEnvironmentVariable("SANTACLAUS_RUN_LIVE_INTEGRATION"),
                    "true",
                    StringComparison.OrdinalIgnoreCase))
            {
                SantaClausWebApiUri = await WaitForResourceAsync("santaclaus-webapi", timeout.Token);
            }
        }
        catch
        {
            await DisposeAsync();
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

        if (_snapshotRoot is not null && Directory.Exists(_snapshotRoot))
        {
            Directory.Delete(_snapshotRoot, recursive: true);
            _snapshotRoot = null;
        }
    }

    private async Task<Uri> WaitForResourceAsync(string resourceName, CancellationToken cancellationToken)
    {
        var endTime = DateTimeOffset.UtcNow + ReadinessTimeout;
        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        while (DateTimeOffset.UtcNow < endTime)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using var description = JsonDocument.Parse(await _cli!.DescribeAsync(cancellationToken));
                if (TryFindResourceEndpoint(description.RootElement, resourceName, out var endpoint))
                {
                    var healthUri = new Uri(endpoint, "/health");
                    using var response = await httpClient.GetAsync(healthUri, cancellationToken);
                    if (response.StatusCode == HttpStatusCode.OK)
                    {
                        return endpoint;
                    }
                }
            }
            catch (InvalidOperationException)
            {
                throw;
            }
            catch (Exception exception) when (exception is HttpRequestException or JsonException)
            {
                // The resource description and endpoint are not available until startup progresses.
            }

            await Task.Delay(PollInterval, cancellationToken);
        }

        throw new TimeoutException($"Aspire resource '{resourceName}' did not become ready.");
    }

    private static bool TryFindResourceEndpoint(JsonElement element, string resourceName, out Uri endpoint)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var isTarget = element.EnumerateObject().Any(property =>
                property.Name.Equals("name", StringComparison.OrdinalIgnoreCase)
                && property.Value.ValueKind == JsonValueKind.String
                && property.Value.GetString() == resourceName);

            if (isTarget && TryFindHttpUri(element, out endpoint))
            {
                return true;
            }

            foreach (var property in element.EnumerateObject())
            {
                if (TryFindResourceEndpoint(property.Value, resourceName, out endpoint))
                {
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (TryFindResourceEndpoint(item, resourceName, out endpoint))
                {
                    return true;
                }
            }
        }

        endpoint = null!;
        return false;
    }

    private static bool TryFindHttpUri(JsonElement element, out Uri endpoint)
    {
        if (element.ValueKind == JsonValueKind.String
            && Uri.TryCreate(element.GetString(), UriKind.Absolute, out var parsed)
            && (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps))
        {
            endpoint = parsed;
            return true;
        }

        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (TryFindHttpUri(property.Value, out endpoint))
                {
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                if (TryFindHttpUri(item, out endpoint))
                {
                    return true;
                }
            }
        }

        endpoint = null!;
        return false;
    }

    private static void CopyBuildInputs(string repositoryRoot, string snapshotRoot)
    {
        CopyDirectory(
            Path.Combine(repositoryRoot, "src"),
            Path.Combine(snapshotRoot, "src"));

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

    private void IsolateSqlVolume(string appHostPath)
    {
        var source = File.ReadAllText(appHostPath);
        var pattern = new Regex(@"\.WithDataVolume\([^)]*\)", RegexOptions.CultureInvariant);
        var matches = pattern.Matches(source);
        if (matches.Count != 1)
        {
            throw new InvalidOperationException(
                $"The AppHost must declare exactly one SQL data volume; found {matches.Count}.");
        }

        var replacement = $".WithDataVolume(\"{SqlVolumeName}\")";
        File.WriteAllText(appHostPath, pattern.Replace(source, replacement, 1));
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
