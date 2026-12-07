using System.Security.Cryptography;
using System.Text.Json;

using Aspiready.Api.Infrastructure;
using Aspiready.Core.Features.Accounts.Recovery;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Aspiready.Api.Features.Accounts.Recovery;

internal sealed class RecoveryCookie(IDataProtectionProvider dataProtection, TimeProvider timeProvider)
{
    public const string Name = "__Host-aspiready-recovery";

    private const string Purpose = "Accounts.Recovery.State";

    private readonly IDataProtector _protector = dataProtection.CreateProtector(Purpose);

    public void Write(HttpResponse response, Guid recoveryId, Guid stateVersion, DateTimeOffset expiresAt)
    {
        ArgumentNullException.ThrowIfNull(response);

        RecoveryCookieState state = new(recoveryId, stateVersion, expiresAt);

        response.Cookies.Append(
            Name,
            _protector.Protect(JsonSerializer.Serialize(state)),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                MaxAge = AccountRecovery.Lifetime,
                IsEssential = true,
            });
    }

    public RecoveryCookieState? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!request.Cookies.TryGetValue(Name, out string? protectedValue) || string.IsNullOrEmpty(protectedValue))
        {
            return null;
        }

        try
        {
            RecoveryCookieState? state = JsonSerializer.Deserialize<RecoveryCookieState>(_protector.Unprotect(protectedValue));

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

    public static ProblemHttpResult Refuse(HttpResponse response)
    {
        Delete(response);

        return ApiProblems.RecoveryInvalid();
    }
}