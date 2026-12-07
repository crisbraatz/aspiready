namespace Aspiready.Api.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;

/// <summary>
/// Confirms the replacement of the recovery key.
/// </summary>
/// <param name="GrantId">The grant of the <c>recoveryKey.regenerate</c> ceremony.</param>
internal sealed record RegenerateRecoveryKeyRequest(Guid? GrantId);