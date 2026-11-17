using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Contracts;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;

namespace Pirloverflow.SaaS.Children.WebApi.Endpoints;

public static class LettersV2Endpoints
{
    public static IEndpointRouteBuilder MapLettersV2Endpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/children/v2/letters", SubmitAsync)
            .AllowAnonymous()
            .WithName("SubmitRegisteredLetterV2")
            .Accepts<SubmitLetterV2Request>("application/json")
            .Produces<SubmissionReceiptV2>(StatusCodes.Status201Created)
            .Produces<SubmissionReceiptV2>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge)
            .ProducesProblem(StatusCodes.Status503ServiceUnavailable);
        return endpoints;
    }

    private static async Task<IResult> SubmitAsync(
        HttpContext httpContext,
        SubmitLetterV2Request request,
        SubmitLetterV2Handler handler,
        IOptions<ChildrenOptions> options,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(httpContext.Request.Headers["Idempotency-Key"], out var requestId)
            || requestId == Guid.Empty)
        {
            return Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "A valid Idempotency-Key GUID is required.",
                type: "https://httpstatuses.com/400");
        }

        var result = await handler.HandleAsync(requestId, request, options.Value.SeasonYear, cancellationToken);
        return result.Kind switch
        {
            SubmissionV2ResultKind.Accepted => Results.Created(
                $"/api/children/v2/letters/{result.Receipt!.LetterId:D}",
                result.Receipt),
            SubmissionV2ResultKind.Replay => Results.Ok(result.Receipt),
            SubmissionV2ResultKind.Invalid => Results.Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "The submitted registration is invalid.",
                type: "https://httpstatuses.com/400"),
            SubmissionV2ResultKind.Conflict => Results.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "The Idempotency-Key was already used with a different request.",
                type: "https://httpstatuses.com/409"),
            SubmissionV2ResultKind.PayloadTooLarge => Results.Problem(
                statusCode: StatusCodes.Status413PayloadTooLarge,
                title: "The encoded event exceeds the configured transport capacity.",
                type: "https://httpstatuses.com/413"),
            _ => Results.Problem(
                statusCode: StatusCodes.Status503ServiceUnavailable,
                title: "Registration is temporarily unavailable; no receipt was accepted.",
                type: "https://httpstatuses.com/503")
        };
    }
}
