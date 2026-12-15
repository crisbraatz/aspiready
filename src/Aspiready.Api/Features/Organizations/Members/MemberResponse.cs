namespace Aspiready.Api.Features.Organizations.Members;

/// <summary>
/// A member of an organization as the list shows them.
/// </summary>
/// <param name="AccountId">The identifier of the member account.</param>
/// <param name="Name">The name of the member.</param>
/// <param name="Email">The e-mail address of the member.</param>
/// <param name="IsSelf">Whether the member is the signed-in account.</param>
/// <param name="PhotoVersion">The version of the photo for <c>GET /api/accounts/{accountId}/photo?v=</c>. Null when the member has no photo.</param>
internal sealed record MemberResponse(Guid AccountId, string Name, string Email, bool IsSelf, Guid? PhotoVersion);