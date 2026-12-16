namespace Aspiready.Api.Features.Organizations.People;

/// <summary>
/// A person as an organization feature labels them.
/// </summary>
/// <param name="State">Either <c>active</c> (a current member), <c>former</c> (removed, blocked or never a member of the organization) or <c>deleted</c> (the account was deleted).</param>
/// <param name="AccountId">The identifier of the account. Null unless the person is active.</param>
/// <param name="Name">The name of the person. Null unless the person is active.</param>
/// <param name="PhotoVersion">The version of the photo for <c>GET /api/accounts/{accountId}/photo?v=</c>. Null when the person is not active or has no photo.</param>
internal sealed record OrganizationPersonResponse(string State, Guid? AccountId, string? Name, Guid? PhotoVersion);