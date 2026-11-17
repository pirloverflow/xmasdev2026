using System.Security.Cryptography;
using System.Text;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure.Persistence;

namespace Pirloverflow.SaaS.Children.Infrastructure.Messaging;

public sealed record ChildrenReplayIntent(
    Guid RequestId,
    DateTimeOffset FromUtc,
    string Reason,
    string ProducerNamespace,
    string EventHubName,
    string RequestHash)
{
    public static ChildrenReplayIntent FromOptions(
        ChildrenOptions options,
        string producerNamespace,
        string eventHubName)
    {
        if (!Guid.TryParse(options.ReplayRequestId, out var requestId)
            || !DateTimeOffset.TryParse(
                options.ReplayFromUtc,
                System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out var fromUtc)
            || string.IsNullOrWhiteSpace(options.ReplayReason))
        {
            throw new InvalidOperationException("The Children replay request triple is incomplete or invalid.");
        }

        var normalizedNamespace = producerNamespace.Trim().ToLowerInvariant();
        var normalizedHubName = eventHubName.Trim().ToLowerInvariant();
        var normalizedReason = options.ReplayReason.Trim();
        fromUtc = fromUtc.ToUniversalTime();
        var hashInput = string.Join(
            "\n",
            fromUtc.ToString("O", System.Globalization.CultureInfo.InvariantCulture),
            normalizedReason,
            normalizedNamespace,
            normalizedHubName);
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hashInput))).ToLowerInvariant();

        return new ChildrenReplayIntent(
            requestId,
            fromUtc,
            normalizedReason,
            normalizedNamespace,
            normalizedHubName,
            hash);
    }

    public static string RuntimeNamespace(ChildrenOptions options, string? producerConnectionString = null)
    {
        if (options.UseLocalTransports != true)
        {
            return options.EventHubsNamespace!.Trim().ToLowerInvariant();
        }

        var endpointSetting = producerConnectionString?
            .Split(';', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(part => part.StartsWith("Endpoint=", StringComparison.OrdinalIgnoreCase));
        if (endpointSetting is not null
            && Uri.TryCreate(endpointSetting["Endpoint=".Length..], UriKind.Absolute, out var endpoint))
        {
            return endpoint.Authority.ToLowerInvariant();
        }

        return "local-eventhubs";
    }

    public bool MatchesRequest(ChildrenReplayRequestRecord request) =>
        RequestId == request.RequestId
        && FromUtc == request.FromUtc
        && string.Equals(Reason, request.Reason, StringComparison.Ordinal);

    public bool MatchesTarget(ChildrenReplayRequestRecord request) =>
        string.Equals(ProducerNamespace, request.ProducerNamespace, StringComparison.Ordinal)
        && string.Equals(EventHubName, request.EventHubName, StringComparison.Ordinal);

    public string MatchOutcome(ChildrenReplayRequestRecord request)
    {
        if (!MatchesRequest(request))
        {
            return "children_replay_request_conflict";
        }

        if (!MatchesTarget(request) || RequestHash != request.RequestHash)
        {
            return request.State is "Pending" or "Running"
                ? "children_replay_target_mismatch"
                : "children_replay_request_conflict";
        }

        return "Accepted";
    }
}
