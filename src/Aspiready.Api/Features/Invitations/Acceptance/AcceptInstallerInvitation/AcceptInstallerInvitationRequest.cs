namespace Aspiready.Api.Features.Invitations.Acceptance.AcceptInstallerInvitation;

/// <summary>
/// The name and the passkey of the new account.
/// </summary>
/// <param name="Name">The display name of the new account. It is trimmed and must have 1 to 100 characters.</param>
/// <param name="Credential">The result of <c>navigator.credentials.create</c> converted with <c>toJSON()</c> and serialized as a JSON string.</param>
/// <param name="Language">The locale of the page the invitee is using (<c>en</c>, <c>pt-BR</c> or <c>es</c>). It becomes the language of the account. Other values are ignored.</param>
internal sealed record AcceptInstallerInvitationRequest(string Name, string Credential, string? Language = null);