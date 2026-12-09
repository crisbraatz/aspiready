namespace Aspiready.Api.Features.Invitations.MemberInvitations.InviteMember;

/// <summary>
/// The person to invite and the role they receive.
/// </summary>
/// <param name="Email">A single e-mail address of at most 256 characters, with no display name.</param>
/// <param name="Role">Either <c>administrator</c> or <c>member</c>.</param>
/// <param name="Language">The language of the invitation e-mail: <c>en</c>, <c>pt-BR</c> or <c>es</c>. Ignored in single-language installations.</param>
internal sealed record InviteMemberRequest(string? Email, string? Role, string? Language);