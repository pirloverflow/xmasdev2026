using System.Text.Json;
using System.Diagnostics;
using System.Net.Mail;
using Microsoft.AspNetCore.Http.Features;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Domain.Letters;

namespace Pirloverflow.SaaS.Children.WebApi.Endpoints;

public static class LettersEndpoints
{
    public static IEndpointRouteBuilder MapLettersEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/letters", SubmitAsync);
        endpoints.MapPost("/api/children/v2/letters", (HttpContext context) =>
            Problem(context, StatusCodes.Status410Gone, "structured_submission_retired",
                "Questa modalità di invio non è più disponibile. Usa /api/letters.", "notRegistered"));
        return endpoints;
    }

    private static async Task<IResult> SubmitAsync(
        HttpContext context,
        SubmitLetterHandler handler,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger("ChildrenLetterSubmission");
        const long maximumRequestBytes = 128 * 1024;
        if (context.Request.ContentLength is > maximumRequestBytes)
        {
            return Problem(context, StatusCodes.Status413PayloadTooLarge,
                "submission_too_large", "Riduci la dimensione della letterina e riprova.", "notRegistered");
        }

        var bodySizeFeature = context.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (bodySizeFeature is { IsReadOnly: false })
        {
            bodySizeFeature.MaxRequestBodySize = maximumRequestBytes;
        }

        if (!context.Request.HasJsonContentType())
        {
            return Problem(context, StatusCodes.Status415UnsupportedMediaType,
                "unsupported_media_type", "Usa il formato JSON.", "notRegistered");
        }

        if (!Guid.TryParse(context.Request.Headers["Idempotency-Key"], out var requestId)
            || requestId == Guid.Empty)
        {
            return Problem(context, StatusCodes.Status400BadRequest,
                "validation_failed", "La chiave di invio non è valida.", "notRegistered");
        }
        Activity.Current?.SetTag("children.request_id", requestId.ToString("D"));

        SubmitLetterRequest? request;
        try
        {
            request = await context.Request.ReadFromJsonAsync<SubmitLetterRequest>(cancellationToken);
        }
        catch (JsonException)
        {
            return Problem(context, StatusCodes.Status400BadRequest,
                "validation_failed", "La richiesta JSON non è valida.", "notRegistered", requestId);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == StatusCodes.Status413PayloadTooLarge)
        {
            return Problem(context, StatusCodes.Status413PayloadTooLarge,
                "submission_too_large", "Riduci la dimensione della letterina e riprova.", "notRegistered", requestId);
        }

        if (request is null)
        {
            return Problem(context, StatusCodes.Status400BadRequest,
                "validation_failed", "La richiesta è vuota.", "notRegistered", requestId);
        }

        var errors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(request.ChildName))
        {
            errors.Add("childName", ["Il nome è obbligatorio."]);
        }

        if (string.IsNullOrWhiteSpace(request.ChildEmail)
            || !MailAddress.TryCreate(request.ChildEmail, out var emailAddress)
            || !string.Equals(emailAddress.Address, request.ChildEmail, StringComparison.Ordinal))
        {
            errors.Add("childEmail", ["L'indirizzo email non è valido."]);
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            errors.Add("text", ["Il testo è obbligatorio."]);
        }

        if (errors.Count > 0)
        {
            return Problem(
                context,
                StatusCodes.Status400BadRequest,
                "validation_failed",
                "Controlla i campi indicati.",
                "notRegistered",
                requestId,
                errors);
        }

        try
        {
            var result = await handler.HandleAsync(requestId, request, cancellationToken);
            return Results.Json(
                new SubmissionReceipt(
                    result.RequestId,
                    Guid.Parse(result.LetterId.Value),
                    result.SubmittedAtUtc),
                statusCode: StatusCodes.Status201Created);
        }
        catch (LetterEventTooLargeException)
        {
            return Problem(context, StatusCodes.Status413PayloadTooLarge,
                "submission_too_large", "Riduci la dimensione della letterina e riprova.", "notRegistered", requestId);
        }
        catch (LetterRegistrationOutcomeUnknownException exception)
        {
            logger.LogError(
                "Letter registration outcome unknown for request {RequestId} with exception type {ExceptionType}.",
                requestId,
                exception.InnerException?.GetType().Name);
            return Problem(context, StatusCodes.Status503ServiceUnavailable,
                "submission_outcome_unknown",
                "Non è stato possibile verificare l'esito. Un nuovo invio può creare un duplicato.",
                "unknown", requestId);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(
                "Letter submission failed for request {RequestId} with exception type {ExceptionType}.",
                requestId,
                exception.GetType().Name);
            return Problem(context, StatusCodes.Status500InternalServerError,
                "unexpected_error", "Non è stato possibile verificare l'esito. Riprova con la stessa richiesta.", "unknown", requestId);
        }
    }

    private static IResult Problem(
        HttpContext context,
        int status,
        string code,
        string detail,
        string outcome,
        Guid? requestId = null,
        IReadOnlyDictionary<string, string[]>? errors = null)
    {
        var problem = new SubmissionProblem
        {
            Type = $"urn:pirloverflow:children:submission:{code}",
            Title = status switch
            {
                StatusCodes.Status409Conflict => "Conflitto nella richiesta",
                StatusCodes.Status410Gone => "Modalità di invio dismessa",
                StatusCodes.Status413PayloadTooLarge => "Letterina troppo grande",
                StatusCodes.Status415UnsupportedMediaType => "Formato non supportato",
                StatusCodes.Status503ServiceUnavailable => "Invio temporaneamente non disponibile",
                >= 500 => "Esito non verificabile",
                _ => "Richiesta non valida"
            },
            Status = status,
            Code = code,
            TraceId = context.TraceIdentifier,
            Outcome = outcome,
            Detail = detail,
            RequestId = requestId,
            Errors = errors?.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal)
        };

        return Results.Json(problem, statusCode: status, contentType: "application/problem+json");
    }
}
