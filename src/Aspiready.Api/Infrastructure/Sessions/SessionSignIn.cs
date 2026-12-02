using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Antiforgery;

using SessionOptions = Aspiready.Core.Features.Accounts.Sessions.SessionOptions;

namespace Aspiready.Api.Infrastructure.Sessions;

internal static class SessionSignIn
{
    public static void Complete(HttpContext httpContext, IAntiforgery antiforgery, SessionOptions sessionOptions, string sessionToken, Guid sessionId, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(antiforgery);
        ArgumentNullException.ThrowIfNull(sessionOptions);

        SessionCookie.Write(httpContext.Response, sessionToken, sessionOptions.AbsoluteLifetime);
        httpContext.User = SessionClaims.CreatePrincipal(new AuthenticatedSession(sessionId, accountId));
        AntiforgeryTokens.Issue(antiforgery, httpContext);
    }
}