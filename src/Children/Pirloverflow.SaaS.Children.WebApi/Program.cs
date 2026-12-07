using System.Text.Json.Serialization;
using Pirloverflow.SaaS.Children.Application.SubmitLetter;
using Pirloverflow.SaaS.Children.Domain.Letters;
using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.WebApi.Endpoints;
using Pirloverflow.SaaS.Children.WebApi.Health;
using Pirloverflow.SaaS.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow);
builder.Services.AddChildrenPersistence(builder.Configuration);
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
