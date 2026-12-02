using Aspiready.Api.Features.Accounts.RecoveryKey.AcknowledgeRecoveryKey;
using Aspiready.Api.Features.Invitations.Acceptance.AcceptInstallerInvitation;
using Aspiready.Api.Features.Invitations.Acceptance.CreatePasskeyOptions;
using Aspiready.Api.Features.Invitations.Acceptance.ExchangeInvitationToken;
using Aspiready.Api.Features.Invitations.Acceptance.GetCurrentInvitation;
using Aspiready.Api.Features.Platform.Localization.GetLocalizationSettings;
using Aspiready.Api.Infrastructure;
using Aspiready.Api.Infrastructure.RateLimiting;
using Aspiready.Core.Infrastructure.Hosting;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

_ = builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

builder.UsePlaceholderSettings();
builder.AddHostDefaults();
builder.AddApiTelemetry();
builder.AddForwardedHeadersDefaults();
builder.AddPlatformPersistence();
builder.AddMessaging();
builder.AddApiIdentity();
builder.AddValkeyRateLimiting();
builder.AddPostgresAndRabbitMqReadiness();
builder.AddApiProblemDetails();
builder.WithoutBackgroundServices();

WebApplication app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseMiddleware<NoStoreMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapHealthEndpoints();
app.MapApiReference();
app.MapAntiforgeryEndpoints();
app.MapGetLocalizationSettings();

RouteGroupBuilder tokenExchange = app.MapGroup("/api/invitations")
    .WithTags("Invitations")
    .RequireRateLimit(RateLimitPolicies.TokenExchange)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = tokenExchange.MapExchangeInvitationToken();

RouteGroupBuilder invitations = app.MapGroup("/api/invitations")
    .WithTags("Invitations")
    .RequireRateLimit(RateLimitPolicies.Invitations)
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = invitations.MapGetCurrentInvitation();
_ = invitations.MapCreatePasskeyOptions();
_ = invitations.MapAcceptInstallerInvitation();

RouteGroupBuilder account = app.MapGroup("/api/account")
    .WithTags("Account")
    .RequireAuthorization()
    .AddEndpointFilter<AntiforgeryEndpointFilter>();

_ = account.MapAcknowledgeRecoveryKey();

await app.RunAsync().ConfigureAwait(false);