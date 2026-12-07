namespace Aspiready.Api.Features.Accounts.Recovery.CompleteRecovery;

/// <summary>
/// The result of completing the recovery.
/// </summary>
/// <param name="RecoveryKey">The new recovery key in groups of four characters. It is shown once and only its hash is stored.</param>
internal sealed record CompleteRecoveryResponse(string RecoveryKey);