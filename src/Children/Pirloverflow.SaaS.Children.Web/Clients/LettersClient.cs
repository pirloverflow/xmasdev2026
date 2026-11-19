using System.Net.Http.Json;
using System.Text.Json;
using Pirloverflow.SaaS.Children.Contracts;

namespace Pirloverflow.SaaS.Children.Web.Clients;

public sealed class LettersClient(HttpClient httpClient)
{
    public async Task<LetterSubmissionOutcome> SubmitAsync(
        PendingLetterSubmission submission,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/letters")
        {
            Content = JsonContent.Create(submission.Payload)
        };
        request.Headers.TryAddWithoutValidation("Idempotency-Key", submission.RequestId.ToString());

        try
        {
            using var response = await httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                try
                {
                    var receipt = await response.Content.ReadFromJsonAsync<SubmissionReceipt>(
                        cancellationToken: cancellationToken);
                    return receipt is null
                        ? LetterSubmissionOutcome.Unknown
                        : new LetterSubmissionOutcome(receipt, null, false);
                }
                catch (JsonException)
                {
                    return LetterSubmissionOutcome.Unknown;
                }
            }

            try
            {
                var problem = await response.Content.ReadFromJsonAsync<SubmissionProblem>(
                    cancellationToken: cancellationToken);
                return problem is null
                    ? LetterSubmissionOutcome.Unknown
                    : new LetterSubmissionOutcome(null, problem, false);
            }
            catch (JsonException)
            {
                return LetterSubmissionOutcome.Unknown;
            }
        }
        catch (HttpRequestException)
        {
            return LetterSubmissionOutcome.Unknown;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return LetterSubmissionOutcome.Unknown;
        }
    }
}

public sealed record PendingLetterSubmission(Guid RequestId, SubmitLetterRequest Payload);

public sealed record LetterSubmissionOutcome(
    SubmissionReceipt? Receipt,
    SubmissionProblem? Problem,
    bool IsUnknown)
{
    public static LetterSubmissionOutcome Unknown { get; } = new(null, null, true);
}
