using System.Text.Json.Serialization;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.WebApi.Endpoints;
using Pirloverflow.SaaS.Children.WebApi.Health;
using Pirloverflow.SaaS.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
var captureMessages = builder.Configuration["OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT"];
if (bool.TryParse(captureMessages, out var captureEnabled) && captureEnabled
    || string.Equals(captureMessages, "1", StringComparison.OrdinalIgnoreCase)
    || string.Equals(captureMessages, "yes", StringComparison.OrdinalIgnoreCase)
    || string.Equals(captureMessages, "on", StringComparison.OrdinalIgnoreCase))
{
    throw new InvalidOperationException("GenAI message-content capture must remain disabled.");
}
builder.AddServiceDefaults();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
builder.Services.AddChildrenPersistence(builder.Configuration);
builder.Services.AddChildrenAzureTransport(builder.Configuration);
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddSafeExceptionHandling();
builder.Services.AddScoped<RegisterLetterHandler>();
builder.Services.AddScoped<SubmitLetterHandler>();
builder.Services.AddHealthChecks()
    .AddCheck<ChildrenDatabaseHealthCheck>("children-database", tags: ["ready"]);

var app = builder.Build();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.MapDefaultEndpoints();
app.MapLettersEndpoints();
app.Run();

public partial class Program { }
