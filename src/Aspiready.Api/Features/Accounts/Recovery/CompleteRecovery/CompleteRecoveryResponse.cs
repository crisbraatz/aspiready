namespace Aspiready.Api.Features.Accounts.Recovery.CompleteRecovery;

/// <summary>
/// The result of completing the recovery.
/// </summary>
/// <param name="RecoveryKey">The new recovery key in groups of four characters. It is shown once and only its hash is stored.</param>
/// <param name="Language">The language of the account (the configured language in single-language installations): <c>en</c>, <c>pt-BR</c> or <c>es</c>.</param>
/// <param name="Appearance">Either <c>System</c>, <c>Light</c> or <c>Dark</c>.</param>
internal sealed record CompleteRecoveryResponse(string RecoveryKey, string Language, string Appearance);