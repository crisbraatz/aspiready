namespace Aspiready.Api.Features.Accounts.Recovery;

/// <summary>
/// The timing of a recovery code request.
/// </summary>
/// <param name="ResendAvailableAt">When a new code can be requested.</param>
/// <param name="ExpiresAt">When the recovery expires if the code is not used.</param>
internal sealed record RecoveryCodeRequestResponse(DateTimeOffset ResendAvailableAt, DateTimeOffset ExpiresAt);