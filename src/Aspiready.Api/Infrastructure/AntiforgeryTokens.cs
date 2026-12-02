using Microsoft.AspNetCore.Antiforgery;

namespace Aspiready.Api.Infrastructure;

internal static class AntiforgeryTokens
{
    public static void Issue(IAntiforgery antiforgery, HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(httpContext);

        AntiforgeryTokenSet tokens = antiforgery.GetAndStoreTokens(httpContext);

        httpContext.Response.Cookies.Append(
            IdentityExtensions.RequestTokenCookieName,
            tokens.RequestToken!,
            new CookieOptions
            {
                HttpOnly = false,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                IsEssential = true,
            });
    }
}