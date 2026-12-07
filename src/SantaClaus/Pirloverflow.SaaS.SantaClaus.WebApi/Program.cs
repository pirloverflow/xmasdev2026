using Pirloverflow.SaaS.SantaClaus.Infrastructure;
using Pirloverflow.SaaS.SantaClaus.WebApi.Errors;
using Pirloverflow.SaaS.SantaClaus.WebApi.Health;
using Pirloverflow.SaaS.SantaClaus.WebApi.Security;
using Pirloverflow.SaaS.SantaClaus.WebApi.Acl;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddSantaClausInfrastructure(builder.Configuration);
builder.Services.AddChildrenLetterSubmittedIntegrationEvent(builder.Configuration);
builder.Services.AddSantaProblemResponses();
builder.Services.AddSantaAuthorization(builder.Configuration);
builder.Services.AddHealthChecks()
    .AddCheck<ChildrenIntakeHealthCheck>("santa-children-intake");

var app = builder.Build();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapDefaultEndpoints();
app.Run();

public partial class Program { }
