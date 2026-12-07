using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Pirloverflow.SaaS.Children.Application.AnalyzeLetter;

namespace Pirloverflow.SaaS.Children.Infrastructure.Analysis;

public sealed class AgentLetterWishAnalyzer(AIAgent agent, TimeSpan timeout) : ILetterWishAnalyzer
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public async Task<IReadOnlyList<AnalyzedWish>> AnalyzeAsync(string text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (timeout <= TimeSpan.Zero)
        {
            throw new InvalidOperationException("The analysis timeout must be positive.");
        }

        using var timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        AgentResponse response;
        try
        {
            response = await agent.RunAsync(text, options: new AgentRunOptions
            {
                ResponseFormat = ChatResponseFormat.ForJsonSchema<WishAnalysis>(JsonOptions, "wish_analysis")
            }, cancellationToken: timeoutSource.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The letter analysis timed out.");
        }

        if (response.FinishReason == ChatFinishReason.ContentFilter)
        {
            throw new AnalysisRefusedException();
        }
        if (response.FinishReason == ChatFinishReason.Length)
        {
            throw new AnalysisTruncatedException();
        }
        if (response.FinishReason != ChatFinishReason.Stop
            || response.Messages.SelectMany(message => message.Contents).Any(content => content is ErrorContent))
        {
            throw new InvalidAnalysisResponseException();
        }

        return ParseResponse(response.Text);
    }

    public static IReadOnlyList<AnalyzedWish> ParseResponse(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > 256 * 1024)
        {
            throw new InvalidAnalysisResponseException();
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            if (HasDuplicateProperties(document.RootElement))
            {
                throw new InvalidAnalysisResponseException();
            }

            var result = JsonSerializer.Deserialize<WishAnalysis>(json, JsonOptions);
            if (result?.Wishes is null || result.Wishes.Any(wish => wish is null || wish.OriginalText is null))
            {
                throw new InvalidAnalysisResponseException();
            }

            return result.Wishes.Select(wish => new AnalyzedWish(wish.OriginalText, wish.OriginalQuantityText)).ToArray();
        }
        catch (JsonException)
        {
            throw new InvalidAnalysisResponseException();
        }
    }

    private static bool HasDuplicateProperties(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject())
            {
                if (!names.Add(property.Name) || HasDuplicateProperties(property.Value))
                {
                    return true;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            return element.EnumerateArray().Any(HasDuplicateProperties);
        }

        return false;
    }

    private sealed record WishAnalysis
    {
        public required List<Wish> Wishes { get; init; }
    }

    private sealed record Wish
    {
        public required string OriginalText { get; init; }
        public required string? OriginalQuantityText { get; init; }
    }
}

public sealed class InvalidAnalysisResponseException()
    : Exception("The analysis response was invalid.");

public sealed class AnalysisRefusedException()
    : Exception("The analysis was refused or filtered.");

public sealed class AnalysisTruncatedException()
    : Exception("The analysis response was truncated.");
