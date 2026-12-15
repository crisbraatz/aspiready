namespace Aspiready.Api.Features.Organizations.Members;

/// <summary>
/// The detail of a member of an organization.
/// </summary>
/// <param name="AccountId">The identifier of the member account.</param>
/// <param name="Name">The name of the member.</param>
/// <param name="Email">The e-mail address of the member.</param>
/// <param name="Role">The role of the member, either <c>administrator</c> or <c>member</c>.</param>
/// <param name="Status">The status of the membership, either <c>active</c> or <c>blocked</c>.</param>
/// <param name="JoinedAt">When the member last joined the organization.</param>
/// <param name="IsSelf">Whether the member is the signed-in account.</param>
/// <param name="Version">The row version of the membership; send it in the <c>If-Match</c> header of the management routes.</param>
/// <param name="ViewerRole">The role of the signed-in account in the organization, either <c>administrator</c> or <c>member</c>.</param>
/// <param name="PhotoVersion">The version of the photo for <c>GET /api/accounts/{accountId}/photo?v=</c>. Null when the member has no photo.</param>
internal sealed record MemberDetailResponse(Guid AccountId, string Name, string Email, string Role, string Status, DateTimeOffset JoinedAt, bool IsSelf, uint Version, string ViewerRole, Guid? PhotoVersion);