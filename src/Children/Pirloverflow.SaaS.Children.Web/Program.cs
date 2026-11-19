using Pirloverflow.SaaS.Children.Web.Clients;
using Pirloverflow.SaaS.Children.Web.Components;
using Pirloverflow.SaaS.Children.Web.Services;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddHttpClient("children-webapi", client =>
    client.BaseAddress = new Uri("http://children-webapi"));
builder.Services.AddHttpClient<LettersClient>(client =>
    client.BaseAddress = new Uri("https+http://children-webapi"));
builder.Services.AddScoped<PendingSubmissionStore>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();
app.MapDefaultEndpoints();

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();

public partial class Program { }
