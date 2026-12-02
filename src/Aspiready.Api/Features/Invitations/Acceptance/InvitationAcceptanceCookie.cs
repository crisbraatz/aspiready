using System.Security.Cryptography;
using System.Text.Json;

using Microsoft.AspNetCore.DataProtection;

namespace Aspiready.Api.Features.Invitations.Acceptance;

internal sealed class InvitationAcceptanceCookie(IDataProtectionProvider dataProtection, TimeProvider timeProvider)
{
    public const string Name = "__Host-aspiready-invitation";

    private const string Purpose = "Invitations.Acceptance";

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);

    private readonly IDataProtector _protector = dataProtection.CreateProtector(Purpose);

    public void Write(HttpResponse response, Guid invitationId, string tokenHash, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(response);

        InvitationAcceptanceState state = new(invitationId, tokenHash, accountId, timeProvider.GetUtcNow() + Lifetime);

        response.Cookies.Append(
            Name,
            _protector.Protect(JsonSerializer.Serialize(state)),
            new CookieOptions
            {
                HttpOnly = true,
                Secure = true,
                SameSite = SameSiteMode.Strict,
                Path = "/",
                MaxAge = Lifetime,
                IsEssential = true,
            });
    }

    public InvitationAcceptanceState? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!request.Cookies.TryGetValue(Name, out string? protectedValue) || string.IsNullOrEmpty(protectedValue))
        {
            return null;
        }

        try
        {
            InvitationAcceptanceState? state = JsonSerializer.Deserialize<InvitationAcceptanceState>(_protector.Unprotect(protectedValue));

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