namespace Aspiready.Api.Features.Accounts.SignIn;

internal sealed record SignInChallengeState(Guid ChallengeId, Guid AccountId, DateTimeOffset ExpiresAt);