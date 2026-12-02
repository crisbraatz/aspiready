using Aspiready.Core.Features.Accounts.Sessions;

namespace Aspiready.Api.Infrastructure.Sessions;

internal static class SessionCookie
{
    public const string Name = "__Host-aspiready-session";

    public static void Write(HttpResponse response, string token, TimeSpan lifetime)
    {
        ArgumentNullException.ThrowIfNull(response);
        ArgumentException.ThrowIfNullOrEmpty(token);

        response.Cookies.Append(
            Name,
            token,
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                MaxAge = lifetime,
                IsEssential = true,
            });
    }

    public static string? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return request.Cookies.TryGetValue(Name, out string? token) && !string.IsNullOrEmpty(token) ? token : null;
    }

    public static string? ReadHash(HttpRequest request)
    {
        string? token = Read(request);

        return token is null ? null : SessionToken.Hash(token);
    }

    public static void Delete(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.Cookies.Delete(Name, new CookieOptions { HttpOnly = true, Secure = true, SameSite = SameSiteMode.Strict, Path = "/" });
    }
}