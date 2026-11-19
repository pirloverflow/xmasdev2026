using System.Diagnostics;

namespace Pirloverflow.SaaS.Children.Testing;

public sealed class AspireCli(string workingDirectory, string appHostPath)
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(5);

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
            cancellationToken);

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
        bool allowNonZeroExit = false)
    {
        var startInfo = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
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
}
