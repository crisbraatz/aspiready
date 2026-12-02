using Aspiready.Api.Infrastructure.RateLimiting;

namespace Aspiready.Api.Features.Accounts.SignIn;

internal sealed class SignInChallengeRateLimitAccountSource(SignInChallengeCookie challengeCookie) : IRateLimitAccountSource
{
    public Guid? Find(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        return challengeCookie.Read(httpContext.Request)?.AccountId;
    }
}