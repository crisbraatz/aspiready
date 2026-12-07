using Aspiready.Api.Features.Accounts.Recovery;
using Aspiready.Api.Features.Accounts.SignIn;
using Aspiready.Api.Features.Invitations.Acceptance;
using Aspiready.Api.Infrastructure.RateLimiting;
using Aspiready.Api.Infrastructure.Sessions;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Accounts.Totp;
using Aspiready.Core.Features.Invitations.Acceptance;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Aspiready.Api.Infrastructure;

internal static class IdentityExtensions
{
    public const string ApplicationName = "aspiready";

    public const string PasskeyStateCookieName = "__Host-aspiready-passkey-state";

    public const string AntiforgeryCookieName = "__Host-aspiready-antiforgery";

    public const string AntiforgeryHeaderName = "X-XSRF-TOKEN";

    public const string RequestTokenCookieName = "XSRF-TOKEN";

    public static WebApplicationBuilder AddApiIdentity(this WebApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Services.AddOptions<PasskeySettings>()
            .Bind(builder.Configuration.GetSection(PasskeySettings.SectionName))
            .Validate(settings => !string.IsNullOrWhiteSpace(settings.ServerDomain), "Passkeys__ServerDomain must be set to the public site domain.")
            .ValidateOnStart();

        _ = builder.Services.AddDataProtection()
            .SetApplicationName(ApplicationName)
            .PersistKeysToDbContext<PlatformDbContext>();

        _ = builder.AddInvitationAcceptance().AddSignInManager();
        _ = builder.AddTotp();
        _ = builder.AddRecovery();

        _ = builder.AddSessionOptions();
        builder.Services.TryAddScoped<SessionAuthenticator>();

        _ = builder.Services.AddAuthentication(SessionAuthenticationDefaults.Scheme)
            .AddScheme<SessionAuthenticationOptions, SessionAuthenticationHandler>(SessionAuthenticationDefaults.Scheme, configureOptions: null)
            .AddCookie(IdentityConstants.TwoFactorUserIdScheme, ConfigurePasskeyStateCookie);
        _ = builder.Services.AddAuthorization();

        _ = builder.Services.AddOptions<IdentityPasskeyOptions>()
            .Configure<IOptions<PasskeySettings>>((options, settings) =>
            {
                options.ServerDomain = settings.Value.ServerDomain;
                options.UserVerificationRequirement = "required";
                options.ResidentKeyRequirement = "required";
            });

        _ = builder.Services.AddAntiforgery(options =>
        {
            options.HeaderName = AntiforgeryHeaderName;
            options.Cookie.Name = AntiforgeryCookieName;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Strict;
        });

        _ = builder.Services.AddSingleton<InvitationAcceptanceCookie>();
        _ = builder.Services.AddSingleton<SignInChallengeCookie>();
        _ = builder.Services.AddSingleton<RecoveryCookie>();
        _ = builder.Services.AddSingleton<IRateLimitAccountSource, SignInChallengeRateLimitAccountSource>();

        return builder;
    }

    private static void ConfigurePasskeyStateCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = PasskeyStateCookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.Path = "/";
    }
}