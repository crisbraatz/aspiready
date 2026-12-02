namespace Aspiready.Api.Features.Accounts.SignIn.GetSignInChallenge;

/// <summary>
/// The state of the partial sign-in that waits for a TOTP code.
/// </summary>
/// <param name="AttemptsRemaining">How many wrong codes are still allowed before the sign-in is discarded.</param>
/// <param name="ExpiresAt">When the partial sign-in expires.</param>
internal sealed record SignInChallengeResponse(int AttemptsRemaining, DateTimeOffset ExpiresAt);