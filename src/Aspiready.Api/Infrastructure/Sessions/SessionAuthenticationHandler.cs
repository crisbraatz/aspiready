using System.Text.Encodings.Web;

using Aspiready.Core.Features.Accounts.Sessions;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Aspiready.Api.Infrastructure.Sessions;

internal sealed class SessionAuthenticationHandler(
    IOptionsMonitor<SessionAuthenticationOptions> options,
    ILoggerFactory loggerFactory,
    UrlEncoder encoder,
    SessionAuthenticator authenticator) : AuthenticationHandler<SessionAuthenticationOptions>(options, loggerFactory, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? token = SessionCookie.Read(Request);

        if (token is null)
        {
            return AuthenticateResult.NoResult();
        }

        AuthenticatedSession? session = await authenticator.AuthenticateAsync(SessionToken.Hash(token), Context.RequestAborted).ConfigureAwait(false);

        return session is null
            ? AuthenticateResult.NoResult()
            : AuthenticateResult.Success(new AuthenticationTicket(SessionClaims.CreatePrincipal(session), Scheme.Name));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        await ApiProblems.AuthenticationRequired().ExecuteAsync(Context).ConfigureAwait(false);
    }

    protected override async Task HandleForbiddenAsync(AuthenticationProperties properties)
    {
        await ApiProblems.Forbidden().ExecuteAsync(Context).ConfigureAwait(false);
    }
}