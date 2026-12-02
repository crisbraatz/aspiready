using System.Security.Cryptography;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.SignIn;

using Microsoft.AspNetCore.DataProtection;

namespace Aspiready.Api.Features.Accounts.SignIn;

internal sealed class SignInChallengeCookie(IDataProtectionProvider dataProtection, TimeProvider timeProvider)
{
    public const string Name = "__Host-aspiready-sign-in";

    private const string Purpose = "Accounts.SignIn.Challenge";

    private readonly IDataProtector _protector = dataProtection.CreateProtector(Purpose);

    public void Write(HttpResponse response, Guid challengeId, Guid accountId, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);

        SignInChallengeState state = new(challengeId, accountId, expiresAt);

        response.Cookies.Append(
            Name,
            _protector.Protect(JsonSerializer.Serialize(state)),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                MaxAge = SignInChallenge.Lifetime,
                IsEssential = true,
            });
    }

    public SignInChallengeState? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!request.Cookies.TryGetValue(Name, out string? protectedValue) || string.IsNullOrEmpty(protectedValue))
        {
            return null;
        }

        try
        {
            SignInChallengeState? state = JsonSerializer.Deserialize<SignInChallengeState>(_protector.Unprotect(protectedValue));

            return state is not null && state.ExpiresAt > timeProvider.GetUtcNow() ? state : null;
        }
        catch (Exception exception) when (exception is CryptographicException or JsonException)
        {
            return null;
        }
    }

    public static void Delete(HttpResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);

        response.Cookies.Delete(Name, new CookieOptions { Secure = true, SameSite = SameSiteMode.Strict, Path = "/" });
    }
}