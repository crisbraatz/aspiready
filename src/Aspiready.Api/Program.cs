using Aspiready.Api.Infrastructure;
using Aspiready.Core.Infrastructure.Hosting;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

_ = builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.AddHostDefaults();
builder.AddApiTelemetry();
builder.AddForwardedHeadersDefaults();

builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

WebApplication app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

app.MapHealthEndpoints();
app.MapApiReference();

await app.RunAsync().ConfigureAwait(false);