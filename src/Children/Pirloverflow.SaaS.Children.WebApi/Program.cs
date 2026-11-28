using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Pirloverflow.SaaS.Children.Application.Abstractions;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Infrastructure.Configuration;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.WebApi.Endpoints;
using Pirloverflow.SaaS.Children.WebApi.Health;
using Pirloverflow.SaaS.ServiceDefaults;

Environment.SetEnvironmentVariable("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", "false");
var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
builder.Services.AddChildrenPersistence(builder.Configuration);
builder.Services.AddChildrenAnalysis(builder.Configuration);
builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);
builder.Services.AddSafeExceptionHandling();
builder.Services.AddScoped<SubmitLetterHandler>(services => new SubmitLetterHandler(
    services.GetRequiredService<ILetterEventStore>(),
    services.GetRequiredService<TimeProvider>(),
    services.GetRequiredService<IOptions<ChildrenOptions>>().Value.SeasonYear,
    analysisRevision: services.GetRequiredService<IOptions<ChildrenAnalysisOptions>>().Value.Revision
        ?? throw new InvalidOperationException("Children analysis revision is required.")));
builder.Services.AddHealthChecks()
    .AddCheck<ChildrenDatabaseHealthCheck>("children-database", tags: ["ready"]);

var app = builder.Build();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.MapDefaultEndpoints();
app.MapLettersV2Endpoints();
app.MapLettersEndpoints();
app.Run();

public partial class Program { }
