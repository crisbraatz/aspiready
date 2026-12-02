namespace Aspiready.Core.Features.Accounts.SignIn.GetSignInChallenge;

public sealed record GetSignInChallengeQuery(Guid ChallengeId, Guid AccountId);