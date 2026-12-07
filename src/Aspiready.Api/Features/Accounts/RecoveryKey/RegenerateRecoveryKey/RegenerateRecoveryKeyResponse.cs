namespace Aspiready.Api.Features.Accounts.RecoveryKey.RegenerateRecoveryKey;

/// <summary>
/// The new recovery key.
/// </summary>
/// <param name="RecoveryKey">The recovery key in groups of four characters. It is shown once and only its hash is stored.</param>
internal sealed record RegenerateRecoveryKeyResponse(string RecoveryKey);