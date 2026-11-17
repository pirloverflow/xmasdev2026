using System.Diagnostics;

namespace Pirloverflow.SaaS.Children.Testing;

public sealed class AspireCli(string workingDirectory, string appHostPath)
{
    private static readonly TimeSpan CommandTimeout = TimeSpan.FromMinutes(5);

    public async Task VerifyVersionAsync(CancellationToken cancellationToken)
    {
        var result = await RunAsync(["--version"], CommandTimeout, cancellationToken);
        if (!result.StandardOutput.TrimStart().StartsWith("13.6.5", StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"Aspire CLI 13.6.5 is required; found '{result.StandardOutput.Trim()}'.");
        }
    }

    public Task StartAsync(CancellationToken cancellationToken) =>
        RunAsync(
            ["start", "--apphost", appHostPath, "--isolated", "--non-interactive", "--nologo"],
            CommandTimeout,
            cancellationToken);

    public async Task<string> DescribeAsync(CancellationToken cancellationToken)
    {
        var result = await RunAsync(
            ["describe", "--apphost", appHostPath, "--format", "Json", "--non-interactive", "--nologo"],
            TimeSpan.FromSeconds(30),
            cancellationToken);
        return result.StandardOutput;
    }

    public Task StopAsync(CancellationToken cancellationToken) =>
        RunAsync(
            ["stop", "--apphost", appHostPath, "--non-interactive", "--nologo"],
            CommandTimeout,
            cancellationToken);

    private async Task<CommandResult> RunAsync(
        IReadOnlyList<string> arguments,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var startInfo = new ProcessStartInfo("aspire")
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
                throw new InvalidOperationException("Aspire CLI process could not be started.");
            }
        }
        catch (System.ComponentModel.Win32Exception exception)
        {
            throw new InvalidOperationException("Aspire CLI is required to run these tests.", exception);
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        var standardOutputTask = process.StandardOutput.ReadToEndAsync(timeoutSource.Token);
        var standardErrorTask = process.StandardError.ReadToEndAsync(timeoutSource.Token);

        try
        {
            await process.WaitForExitAsync(timeoutSource.Token);
            var standardOutput = await standardOutputTask;
            _ = await standardErrorTask;

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException(
                    $"Aspire CLI command '{string.Join(' ', arguments)}' failed with exit code {process.ExitCode}.");
            }

            return new CommandResult(standardOutput);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(CancellationToken.None);
            }

            throw new TimeoutException(
                $"Aspire CLI command '{string.Join(' ', arguments)}' exceeded {timeout}.");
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

    private sealed record CommandResult(string StandardOutput);
}
