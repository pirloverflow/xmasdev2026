using System.Diagnostics;
using System.Text.Json;

namespace Pirloverflow.SaaS.Children.Testing;

public sealed class AspireCli(string workingDirectory, string appHostPath)
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(5);
    private const string OwnershipConfirmation =
        "I_CONFIRM_THE_CHILDREN_SQL_AND_EVENT_HUB_ARE_DEDICATED_TO_THIS_TEST_RUN";
    private const string StreamingOwnershipConfirmation =
        "I_CONFIRM_THE_CHILDREN_SOURCE_TARGET_EVENT_HUBS_AND_CHECKPOINT_CONTAINER_ARE_DEDICATED_TO_THIS_TEST_RUN";

    public static void ValidateAzureTestEnvironment()
    {
        var confirmation = GetRequiredEnvironmentVariable("CHILDREN_TEST_AZURE_OWNERSHIP_CONFIRMATION");
        if (!string.Equals(confirmation, OwnershipConfirmation, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Set CHILDREN_TEST_AZURE_OWNERSHIP_CONFIRMATION only after verifying the SQL database and Event Hub are dedicated to this test run.");
        }

        foreach (var name in new[]
        {
            "CHILDREN_TEST_AZURE_SUBSCRIPTION_ID",
            "CHILDREN_TEST_AZURE_TENANT_ID",
            "CHILDREN_TEST_EVENT_HUB_NAMESPACE",
            "CHILDREN_TEST_SQL_RUNTIME_CONNECTION",
            "CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION",
            "CHILDREN_TEST_SQL_PROBE_CONNECTION",
            "CHILDREN_TEST_CES_MASTER_KEY_PASSWORD",
            "CHILDREN_TEST_EVENTHUBS_CONNECTION_STRING"
        })
        {
            _ = GetRequiredEnvironmentVariable(name);
        }

        var runtimeConnection = GetRequiredEnvironmentVariable("CHILDREN_TEST_SQL_RUNTIME_CONNECTION");
        var migrationsConnection = GetRequiredEnvironmentVariable("CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION");
        var probeConnection = GetRequiredEnvironmentVariable("CHILDREN_TEST_SQL_PROBE_CONNECTION");
        if (string.Equals(runtimeConnection, migrationsConnection, StringComparison.Ordinal)
            || string.Equals(runtimeConnection, probeConnection, StringComparison.Ordinal)
            || string.Equals(migrationsConnection, probeConnection, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Runtime, migrations, and test-probe SQL connections must use distinct principals.");
        }

        if (IsStreamingAdapterTestEnabled)
        {
            if (!string.Equals(
                    GetRequiredEnvironmentVariable("CHILDREN_TEST_STREAMING_OWNERSHIP_CONFIRMATION"),
                    StreamingOwnershipConfirmation,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "The live streaming adapter test requires explicit ownership confirmation for source, target, and checkpoint resources.");
            }

            foreach (var name in new[]
            {
                "CHILDREN_TEST_CES_SOURCE_NAMESPACE",
                "CHILDREN_TEST_TARGET_EVENTHUB_NAMESPACE",
                "CHILDREN_TEST_CES_SOURCE_DATABASE",
                "CHILDREN_TEST_STREAMING_CHECKPOINT_CONTAINER_URI",
                "CHILDREN_TEST_TARGET_EVENTHUBS_CONNECTION_STRING"
            })
            {
                _ = GetRequiredEnvironmentVariable(name);
            }
        }
    }

    public static bool IsStreamingAdapterTestEnabled =>
        string.Equals(
            Environment.GetEnvironmentVariable("CHILDREN_TEST_STREAMING_ADAPTER_ENABLED"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    public async Task VerifyAzureContextAsync(CancellationToken cancellationToken)
    {
        var result = await RunAsync(
            "az",
            ["account", "show", "--output", "json", "--only-show-errors"],
            CommandTimeout,
            cancellationToken);
        using var account = JsonDocument.Parse(result.StandardOutput);
        var subscriptionId = account.RootElement.GetProperty("id").GetString();
        var tenantId = account.RootElement.GetProperty("tenantId").GetString();
        if (!string.Equals(
                subscriptionId,
                GetRequiredEnvironmentVariable("CHILDREN_TEST_AZURE_SUBSCRIPTION_ID"),
                StringComparison.OrdinalIgnoreCase)
            || !string.Equals(
                tenantId,
                GetRequiredEnvironmentVariable("CHILDREN_TEST_AZURE_TENANT_ID"),
                StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "The active Azure CLI tenant or subscription does not match the confirmed test resources.");
        }
    }

    public async Task VerifyVersionAsync(CancellationToken cancellationToken)
    {
        var result = await RunAsync("aspire", ["--version"], CommandTimeout, cancellationToken);
        if (!result.StandardOutput.TrimStart().StartsWith("13.6.5", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Aspire CLI 13.6.5 is required; found '{result.StandardOutput.Trim()}'.");
        }
    }

    public Task StartAsync(CancellationToken cancellationToken) =>
        RunAsync(
            "aspire",
            ["start", "--apphost", appHostPath, "--isolated", "--non-interactive", "--nologo"],
            CommandTimeout,
            cancellationToken,
            environment: GetAppHostEnvironment());

    public Task BuildProjectAsync(string projectPath, CancellationToken cancellationToken) =>
        RunAsync(
            "dotnet",
            ["build", projectPath, "--configuration", "Debug", "--verbosity", "quiet", "--disable-build-servers"],
            CommandTimeout,
            cancellationToken);

    public async Task<string> DescribeAsync(CancellationToken cancellationToken)
    {
        var result = await RunAsync(
            "aspire",
            ["describe", "--apphost", appHostPath, "--format", "Json", "--non-interactive", "--nologo"],
            TimeSpan.FromSeconds(30),
            cancellationToken);
        return result.StandardOutput;
    }

    public Task WaitAsync(string resourceName, TimeSpan timeout, CancellationToken cancellationToken) =>
        RunAsync(
            "aspire",
            ["wait", resourceName, "--apphost", appHostPath, "--timeout", timeout.TotalSeconds.ToString("0"), "--non-interactive", "--nologo"],
            timeout,
            cancellationToken);

    public async Task<bool> WaitForFailureAsync(
        string resourceName,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var result = await RunAsync(
            "aspire",
            ["wait", resourceName, "--apphost", appHostPath, "--timeout", timeout.TotalSeconds.ToString("0"), "--non-interactive", "--nologo"],
            timeout,
            cancellationToken,
            allowNonZeroExit: true);
        return result.ExitCode != 0;
    }

    public Task ExecuteResourceCommandAsync(
        string resourceName,
        string commandName,
        CancellationToken cancellationToken) =>
        RunAsync(
            "aspire",
            ["resource", resourceName, commandName, "--apphost", appHostPath, "--non-interactive", "--nologo"],
            CommandTimeout,
            cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) =>
        RunAsync(
            "aspire",
            ["stop", "--apphost", appHostPath, "--non-interactive", "--nologo"],
            CommandTimeout,
            cancellationToken);

    private async Task<CommandResult> RunAsync(
        string executable,
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken,
        bool allowNonZeroExit = false,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var name in startInfo.Environment.Keys
                     .Where(name => name.StartsWith("CHILDREN_TEST_", StringComparison.OrdinalIgnoreCase))
                     .ToArray())
        {
            startInfo.Environment.Remove(name);
        }

        if (environment is not null)
        {
            foreach (var (name, value) in environment)
            {
                startInfo.Environment[name] = value;
            }
        }

        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        try
        {
            if (!process.Start())
            {
                throw new InvalidOperationException($"'{executable}' process could not be started.");
            }
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new InvalidOperationException($"'{executable}' is required to run these tests.", exception);
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        var standardOutputTask = process.StandardOutput.ReadToEndAsync(timeoutSource.Token);
        var standardErrorTask = process.StandardError.ReadToEndAsync(timeoutSource.Token);

        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
            var standardOutput = await standardOutputTask;
            var standardError = await standardErrorTask;

            if (process.ExitCode != 0 && !allowNonZeroExit)
            {
                throw new InvalidOperationException(
                    $"Command '{executable} {string.Join(' ', arguments)}' failed with exit code {process.ExitCode}: {standardError.Trim()}");
            }

            return new CommandResult(standardOutput, process.ExitCode);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }

            throw new TimeoutException(
                $"Command '{executable} {string.Join(' ', arguments)}' exceeded {timeout}.");
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }

            throw;
        }
    }

    private sealed record CommandResult(string StandardOutput, int ExitCode);

    private static Dictionary<string, string> GetAppHostEnvironment()
    {
        var environment = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["CHILDREN_AI_ENDPOINT"] = "https://children-ai-test.invalid",
            ["CHILDREN_AI_DEPLOYMENT"] = "children-test-fake",
            ["CHILDREN_ANALYSIS_REVISION"] = "children-test-fake-v1",
            ["CHILDREN_ANALYSIS_TEST_FAKE"] = "true",
            ["Parameters__eventHubNamespace"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_EVENT_HUB_NAMESPACE"),
            ["Parameters__cesMasterKeyPassword"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_CES_MASTER_KEY_PASSWORD"),
            ["ConnectionStrings__SqlServer"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_SQL_RUNTIME_CONNECTION"),
            ["ConnectionStrings__SqlServerMigrations"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_SQL_MIGRATIONS_CONNECTION"),
            ["ConnectionStrings__ChildrenTestProbe"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_SQL_PROBE_CONNECTION")
        };
        if (!IsSantaClausLiveIntegrationEnabled)
        {
            environment["CHILDREN_TEST_EXCLUDE_SANTACLAUS"] = "true";
        }

        if (IsStreamingAdapterTestEnabled)
        {
            environment["CHILDREN_STREAMING_ADAPTER_ENABLED"] = "true";
            environment["SANTA_USE_LOCAL_TRANSPORTS"] = "false";
            environment["CHILDREN_CES_SOURCE_NAMESPACE"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_CES_SOURCE_NAMESPACE");
            environment["CHILDREN_TARGET_EVENTHUB_NAMESPACE"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_TARGET_EVENTHUB_NAMESPACE");
            environment["CHILDREN_CES_SOURCE_DATABASE"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_CES_SOURCE_DATABASE");
            environment["CHILDREN_STREAMING_CHECKPOINT_CONTAINER_URI"] =
                GetRequiredEnvironmentVariable("CHILDREN_TEST_STREAMING_CHECKPOINT_CONTAINER_URI");
        }

        return environment;
    }

    public static bool IsSantaClausLiveIntegrationEnabled =>
        string.Equals(
            Environment.GetEnvironmentVariable("SANTACLAUS_RUN_LIVE_INTEGRATION"),
            "true",
            StringComparison.OrdinalIgnoreCase);

    private static string GetRequiredEnvironmentVariable(string name) =>
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))
            ? Environment.GetEnvironmentVariable(name)!
            : throw new InvalidOperationException($"The required test setting '{name}' is not configured.");
}
