namespace Aspiready.Api.Features.Organizations.Members.ChangeMemberRole;

/// <summary>
/// The new role of a member.
/// </summary>
/// <param name="Role">Either <c>administrator</c> or <c>member</c>.</param>
internal sealed record ChangeMemberRoleRequest(string? Role);