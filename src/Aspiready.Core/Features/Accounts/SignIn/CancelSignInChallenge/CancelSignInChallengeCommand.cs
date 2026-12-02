namespace Aspiready.Core.Features.Accounts.SignIn.CancelSignInChallenge;

public sealed record CancelSignInChallengeCommand(Guid ChallengeId, Guid AccountId);