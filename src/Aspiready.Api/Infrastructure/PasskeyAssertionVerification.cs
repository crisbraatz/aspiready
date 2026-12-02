using Aspiready.Core.Features.Accounts;

using Microsoft.AspNetCore.Identity;

namespace Aspiready.Api.Infrastructure;

internal sealed record PasskeyAssertionVerification(string? ChallengeHash, PasskeyAssertionResult<Account>? Assertion)
{
    public static PasskeyAssertionVerification Refused(string? challengeHash)
    {
        return new PasskeyAssertionVerification(challengeHash, Assertion: null);
    }
}