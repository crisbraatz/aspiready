namespace Aspiready.Api.Features.Invitations.Management.ChangeOrganizationInvitationRecipient;

/// <summary>
/// The person to invite.
/// </summary>
/// <param name="Email">A single e-mail address of at most 256 characters, with no display name.</param>
/// <param name="Language">The language of the invitation e-mail: <c>en</c>, <c>pt-BR</c> or <c>es</c>. Ignored in single-language installations.</param>
internal sealed record ChangeOrganizationInvitationRecipientRequest(string? Email, string? Language);