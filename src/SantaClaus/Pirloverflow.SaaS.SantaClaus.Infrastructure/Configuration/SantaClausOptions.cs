using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Pirloverflow.SaaS.SantaClaus.Infrastructure.Configuration;

public sealed class SantaClausOptions
{
    public const string SectionName = "SantaClaus";

    public bool? UseLocalTransports { get; set; }

    public string? EventHubsNamespace { get; set; }

    public string? ServiceBusNamespace { get; set; }

    public string? AiEndpoint { get; set; }

    public string? AiDeployment { get; set; }

    public string? AiModelId { get; set; } = "gpt-5.4-mini";

    public string? AiModelVersion { get; set; } = "2026-03-17";

    public IntakeOptions Intake { get; set; } = new();

    public EvaluationOptions Evaluation { get; set; } = new();

    public OutboxOptions Outbox { get; set; } = new();

    public sealed class IntakeOptions
    {
        public string Transport { get; set; } = "EventHubs";

        public string QueueName { get; set; } = "children-letter-submitted";

        public string EventHubName { get; set; } = "children-letters";

        public string ConsumerGroupName { get; set; } = "santaclaus-intake";

        public string CheckpointContainerName { get; set; } = "santaclaus-intake-checkpoints";

        public string? CheckpointContainerUri { get; set; }
    }

    public sealed class EvaluationOptions
    {
        public RetryOptions Retry { get; set; } = new()
        {
            MaxAttempts = 5,
            InitialDelaySeconds = 2,
            MaxDelaySeconds = 30,
            MaxElapsedSeconds = 900,
            AttemptTimeoutSeconds = 60
        };
    }

    public sealed class OutboxOptions
    {
        public RetryOptions Retry { get; set; } = new()
        {
            MaxAttempts = 8,
            InitialDelaySeconds = 5,
            MaxDelaySeconds = 60,
            MaxElapsedSeconds = 900,
            AttemptTimeoutSeconds = 30
        };
    }

    public sealed class RetryOptions
    {
        public int MaxAttempts { get; set; }

        public int InitialDelaySeconds { get; set; }

        public int MaxDelaySeconds { get; set; }

        public int MaxElapsedSeconds { get; set; }

        public int AttemptTimeoutSeconds { get; set; }

        public string ConfigurationRevision { get; set; } = "initial";
    }
}

public sealed class SantaClausOptionsValidator(IConfiguration configuration) : IValidateOptions<SantaClausOptions>
{
    private static readonly Regex ContainerNamePattern = new(
        "^(?=.{3,63}$)[a-z0-9]+(?:-[a-z0-9]+)*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);
    private static readonly Regex NamespacePattern = new(
        "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\\.servicebus\\.windows\\.net$",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public ValidateOptionsResult Validate(string? name, SantaClausOptions options)
    {
        var failures = new List<string>();
        if (options.Intake.Transport is not ("EventHubs" or "ServiceBus" or "MufloneServiceBus"))
        {
            failures.Add("SantaClaus:Intake:Transport must be EventHubs, ServiceBus, or MufloneServiceBus.");
        }
        if (options.Intake.Transport == "ServiceBus"
            && (string.IsNullOrWhiteSpace(options.Intake.QueueName)
                || string.IsNullOrWhiteSpace(configuration.GetConnectionString("ChildrenIntakeServiceBus"))))
        {
            failures.Add("Service Bus intake requires a queue name and ConnectionStrings:ChildrenIntakeServiceBus.");
        }
        var mufloneServiceBusEnabled = configuration.GetValue<bool>("Muflone:ServiceBus:Enabled");
        if (options.Intake.Transport == "MufloneServiceBus")
        {
            if (!mufloneServiceBusEnabled)
            {
                failures.Add("MufloneServiceBus intake requires Muflone:ServiceBus:Enabled=true.");
            }
            if (string.IsNullOrWhiteSpace(configuration["Muflone:ServiceBus:ConnectionString"])
                || string.IsNullOrWhiteSpace(configuration["Muflone:ServiceBus:ClientId"]))
            {
                failures.Add("MufloneServiceBus intake requires Muflone:ServiceBus:ConnectionString and ClientId.");
            }
        }
        else if (mufloneServiceBusEnabled)
        {
            failures.Add("Muflone:ServiceBus:Enabled can be true only when SantaClaus:Intake:Transport is MufloneServiceBus.");
        }
        ValidateRetry(options.Evaluation.Retry, "SantaClaus:Evaluation:Retry", failures);
        ValidateRetry(options.Outbox.Retry, "SantaClaus:Outbox:Retry", failures);

        if (string.IsNullOrWhiteSpace(configuration.GetConnectionString("SqlServer")))
        {
            failures.Add("ConnectionStrings:SqlServer is required.");
        }

        // if (options.UseLocalTransports is null)
        // {
        //     failures.Add("SantaClaus:UseLocalTransports must be explicitly configured.");
        // }
        // else if (options.UseLocalTransports.Value)
        // {
        //     if (!string.IsNullOrWhiteSpace(options.EventHubsNamespace)
        //         || !string.IsNullOrWhiteSpace(options.ServiceBusNamespace)
        //         || !string.IsNullOrWhiteSpace(options.Intake.CheckpointContainerUri))
        //     {
        //         failures.Add("Local transports cannot be combined with supplied live Azure resource coordinates.");
        //     }
        // }
        // else
        // {
        //     ValidateNamespace(options.EventHubsNamespace, "SantaClaus:EventHubsNamespace", failures);
        //     ValidateNamespace(options.ServiceBusNamespace, "SantaClaus:ServiceBusNamespace", failures);
        //     ValidateAbsoluteUri(options.Intake.CheckpointContainerUri, "SantaClaus:Intake:CheckpointContainerUri", failures);
        //     ValidateAbsoluteUri(options.AiEndpoint, "SantaClaus:AiEndpoint", failures);
        // }

        // if (string.IsNullOrWhiteSpace(options.AiDeployment)
        //     || string.IsNullOrWhiteSpace(options.AiModelId)
        //     || string.IsNullOrWhiteSpace(options.AiModelVersion))
        // {
        //     failures.Add("SantaClaus AI deployment, model ID, and model version must be configured.");
        // }
        //
        // if (!ContainerNamePattern.IsMatch(options.Intake.CheckpointContainerName))
        // {
        //     failures.Add("SantaClaus:Intake:CheckpointContainerName must be a valid lowercase Azure Blob container name.");
        // }
        //
        // if (string.IsNullOrWhiteSpace(options.Intake.EventHubName)
        //     || string.IsNullOrWhiteSpace(options.Intake.ConsumerGroupName))
        // {
        //     failures.Add("SantaClaus intake hub and consumer group names must be nonblank.");
        // }

        if (!string.IsNullOrWhiteSpace(options.Intake.CheckpointContainerUri)
            && Uri.TryCreate(options.Intake.CheckpointContainerUri, UriKind.Absolute, out var checkpointUri)
            && !checkpointUri.AbsolutePath.TrimEnd('/').EndsWith(
                "/" + options.Intake.CheckpointContainerName,
                StringComparison.OrdinalIgnoreCase))
        {
            failures.Add("SantaClaus:Intake:CheckpointContainerUri must identify the configured checkpoint container.");
        }

        if (IsEnabled(configuration["OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT"]))
        {
            failures.Add("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT must not be enabled.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void ValidateRetry(
        SantaClausOptions.RetryOptions retry,
        string prefix,
        ICollection<string> failures)
    {
        if (retry.MaxAttempts <= 0
            || retry.InitialDelaySeconds <= 0
            || retry.MaxDelaySeconds <= 0
            || retry.MaxElapsedSeconds <= 0
            || retry.AttemptTimeoutSeconds <= 0)
        {
            failures.Add($"{prefix} values must all be positive integers.");
        }

        if (retry.MaxDelaySeconds < retry.InitialDelaySeconds)
        {
            failures.Add($"{prefix}:MaxDelaySeconds must be at least InitialDelaySeconds.");
        }

        if (retry.MaxElapsedSeconds < retry.AttemptTimeoutSeconds)
        {
            failures.Add($"{prefix}:MaxElapsedSeconds must be at least AttemptTimeoutSeconds.");
        }

        if (string.IsNullOrWhiteSpace(retry.ConfigurationRevision))
        {
            failures.Add($"{prefix}:ConfigurationRevision must be nonblank.");
        }
    }

    private static void ValidateNamespace(string? value, string setting, ICollection<string> failures)
    {
        if (string.IsNullOrWhiteSpace(value) || !NamespacePattern.IsMatch(value))
        {
            failures.Add($"{setting} must be a fully qualified Azure namespace.");
        }
    }

    private static void ValidateAbsoluteUri(string? value, string setting, ICollection<string> failures)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("https" or "http"))
        {
            failures.Add($"{setting} must be an absolute HTTP(S) URI.");
        }
    }

    private static bool IsEnabled(string? value) =>
        bool.TryParse(value, out var enabled) && enabled
        || string.Equals(value, "1", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "yes", StringComparison.OrdinalIgnoreCase)
        || string.Equals(value, "on", StringComparison.OrdinalIgnoreCase);
}
