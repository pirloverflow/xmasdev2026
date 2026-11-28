namespace Pirloverflow.SaaS.Children.WebApi.Endpoints;

public static class LettersV2Endpoints
{
    public static IEndpointRouteBuilder MapLettersV2Endpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/children/v2/letters", Retired)
            .AllowAnonymous()
            .WithName("SubmitRegisteredLetterV2")
            .ProducesProblem(StatusCodes.Status410Gone);
        return endpoints;
    }

    private static IResult Retired() => Results.Problem(
        statusCode: StatusCodes.Status410Gone,
        title: "L'invio strutturato non è più disponibile.",
        detail: "Usa la route pubblica /api/letters.",
        type: "urn:pirloverflow:children:submission:structured_submission_retired",
        extensions: new Dictionary<string, object?>
        {
            ["code"] = "structured_submission_retired"
        });
}
