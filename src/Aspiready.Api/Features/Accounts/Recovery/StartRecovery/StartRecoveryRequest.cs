namespace Aspiready.Api.Features.Accounts.Recovery.StartRecovery;

/// <summary>
/// The e-mail address of the account to recover.
/// </summary>
/// <param name="Email">A valid e-mail address of at most 256 characters.</param>
internal sealed record StartRecoveryRequest(string? Email);