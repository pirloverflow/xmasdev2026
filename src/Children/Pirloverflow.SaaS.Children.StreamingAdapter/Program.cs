using Microsoft.AspNetCore.Builder;
using Pirloverflow.SaaS.Children.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
builder.AddServiceDefaults();
builder.AddDefaultHealthChecks();
builder.Services.AddChildrenStreamingAdapter(builder.Configuration);

var app = builder.Build();
app.MapDefaultEndpoints();
await app.RunAsync();
