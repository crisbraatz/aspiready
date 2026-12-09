namespace Aspiready.Api.Features.Platform.Organizations.ListPlatformOrganizationMembers;

/// <summary>
/// A member of an organization.
/// </summary>
/// <param name="AccountId">The identifier of the account.</param>
/// <param name="Name">The account name.</param>
/// <param name="Email">The account e-mail address.</param>
/// <param name="Role">Either <c>administrator</c> or <c>member</c>.</param>
/// <param name="Status">Either <c>active</c> or <c>blocked</c>. Removed members are not listed.</param>
internal sealed record PlatformOrganizationMemberResponse(Guid AccountId, string Name, string Email, string Role, string Status);