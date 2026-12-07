namespace Aspiready.Api.Features.Accounts.Recovery.GetRecovery;

/// <summary>
/// The state of the recovery the browser carries.
/// </summary>
/// <param name="Stage">Either <c>proof</c> (waiting for the code and the recovery key) or <c>session</c> (proof accepted).</param>
/// <param name="ExpiresAt">When the recovery expires.</param>
/// <param name="ResendAvailableAt">In the proof stage, when a new code can be requested. Otherwise null.</param>
/// <param name="AttemptsRemaining">In the proof stage, how many wrong proofs are still allowed. Otherwise null.</param>
/// <param name="PasskeyRegistered">In the session stage, whether the new passkey was registered. Otherwise null.</param>
/// <param name="TotpRequired">In the session stage, whether a new authenticator secret is needed. Otherwise null.</param>
/// <param name="TotpConfirmed">In the session stage, whether the new authenticator secret was confirmed. Otherwise null.</param>
internal sealed record RecoveryStateResponse(
    string Stage,
    DateTimeOffset ExpiresAt,
    DateTimeOffset? ResendAvailableAt,
    int? AttemptsRemaining,
    bool? PasskeyRegistered,
    bool? TotpRequired,
    bool? TotpConfirmed);