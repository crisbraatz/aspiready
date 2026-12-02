using System.Security.Claims;

using Aspiready.Core.Features.Accounts.Sessions;

namespace Aspiready.Api.Infrastructure.Sessions;

internal static class SessionClaims
{
    public const string SessionId = "aspiready:session";

    public static AuthenticatedSession? Read(ClaimsPrincipal principal)
    {
        ArgumentNullException.ThrowIfNull(principal);

        bool hasAccount = Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out Guid accountId);
        bool hasSession = Guid.TryParse(principal.FindFirstValue(SessionId), out Guid sessionId);

        return hasAccount && hasSession ? new AuthenticatedSession(sessionId, accountId) : null;
    }

    public static ClaimsPrincipal CreatePrincipal(AuthenticatedSession session)
    {
        ArgumentNullException.ThrowIfNull(session);

        ClaimsIdentity identity = new(
            [
                new Claim(ClaimTypes.NameIdentifier, session.AccountId.ToString()),
                new Claim(SessionId, session.SessionId.ToString()),
            ],
            SessionAuthenticationDefaults.Scheme);

        return new ClaimsPrincipal(identity);
    }
}