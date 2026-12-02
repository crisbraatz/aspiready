using Aspiready.Api.Features.Invitations.Acceptance;
using Aspiready.Core.Features.Invitations.Acceptance;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Aspiready.Api.Infrastructure;

internal static class IdentityExtensions
{
    public const string ApplicationName = "aspiready";

    public const string SessionCookieName = "__Host-aspiready-session";

    public const string PasskeyStateCookieName = "__Host-aspiready-passkey-state";

    public const string AntiforgeryCookieName = "__Host-aspiready-antiforgery";

    public const string AntiforgeryHeaderName = "X-XSRF-TOKEN";

    public const string RequestTokenCookieName = "XSRF-TOKEN";

    public static readonly TimeSpan SessionIdleTimeout = TimeSpan.FromHours(8);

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

        _ = builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
        _ = builder.Services.Configure<CookieAuthenticationOptions>(IdentityConstants.TwoFactorUserIdScheme, ConfigurePasskeyStateCookie);
        _ = builder.Services.AddAuthorization();
        _ = builder.Services.ConfigureApplicationCookie(ConfigureSessionCookie);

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

        return builder;
    }

    private static void ConfigurePasskeyStateCookie(CookieAuthenticationOptions options)
    {
        ConfigureCookie(options.Cookie, PasskeyStateCookieName, SameSiteMode.Strict);
    }

    private static void ConfigureCookie(CookieBuilder cookie, string name, SameSiteMode sameSite)
    {
        cookie.Name = name;
        cookie.HttpOnly = true;
        cookie.SecurePolicy = CookieSecurePolicy.Always;
        cookie.SameSite = sameSite;
        cookie.Path = "/";
    }

    private static void ConfigureSessionCookie(CookieAuthenticationOptions options)
    {
        ConfigureCookie(options.Cookie, SessionCookieName, SameSiteMode.Lax);
        options.ExpireTimeSpan = SessionIdleTimeout;
        options.SlidingExpiration = true;

        options.Events.OnRedirectToLogin = context => ApiProblems.AuthenticationRequired().ExecuteAsync(context.HttpContext);
        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;

            return Task.CompletedTask;
        };
    }
}