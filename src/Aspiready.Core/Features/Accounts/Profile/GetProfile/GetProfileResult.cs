namespace Aspiready.Core.Features.Accounts.Profile.GetProfile;

public sealed record GetProfileResult(GetProfileOutcome Outcome, AccountProfile? Profile)
{
    public static GetProfileResult NotFound { get; } = new(GetProfileOutcome.AccountNotFound, Profile: null);
}