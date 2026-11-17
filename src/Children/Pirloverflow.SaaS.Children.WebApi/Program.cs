using Pirloverflow.SaaS.Children.Infrastructure;
using Pirloverflow.SaaS.Children.WebApi.Endpoints;
using Pirloverflow.SaaS.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.Services.AddChildrenInfrastructure(builder.Configuration);
builder.Services.AddSafeExceptionHandling();

var app = builder.Build();
app.UseExceptionHandler();
app.UseHttpsRedirection();
app.MapDefaultEndpoints();
app.MapLettersV2Endpoints();
app.Run();

public partial class Program { }
