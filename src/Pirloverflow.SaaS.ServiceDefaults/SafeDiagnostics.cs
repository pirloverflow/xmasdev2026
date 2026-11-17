using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Pirloverflow.SaaS.ServiceDefaults;

public static class SafeDiagnostics
{
    public static IServiceCollection AddSafeExceptionHandling(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddExceptionHandler<SafeExceptionHandler>();
        return services;
    }

    public static void LogUnhandledRequest(
        ILogger logger,
        Exception exception,
        string correlationId)
    {
        var failureCode = exception switch
        {
            OperationCanceledException => "request_cancelled",
            TimeoutException => "timeout",
            _ => "unexpected_error"
        };
        logger.LogError(
            "Unhandled request failure. Code={Code} CorrelationId={CorrelationId}",
            failureCode,
            correlationId);
    }
}

public sealed class SafeExceptionHandler(
    ILogger<SafeExceptionHandler> logger,
    IProblemDetailsService problemDetailsService) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var correlationId = httpContext.TraceIdentifier;
        SafeDiagnostics.LogUnhandledRequest(logger, exception, correlationId);

        var problemDetails = new ProblemDetails
        {
            Type = "urn:pirloverflow:problems:unexpected_error",
            Title = "An unexpected error occurred.",
            Status = StatusCodes.Status500InternalServerError
        };
        problemDetails.Extensions["code"] = "unexpected_error";
        problemDetails.Extensions["correlationId"] = correlationId;

        httpContext.Response.StatusCode = problemDetails.Status.Value;
        await problemDetailsService.WriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problemDetails
        });
        return true;
    }
}
