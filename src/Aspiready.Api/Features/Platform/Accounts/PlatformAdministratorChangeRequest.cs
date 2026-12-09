namespace Aspiready.Api.Features.Platform.Accounts;

/// <summary>
/// Confirms a change of platform administrator access.
/// </summary>
/// <param name="GrantId">The grant of the <c>platformAdministrator.grant</c> or <c>platformAdministrator.revoke</c> ceremony for this account, completed by the caller.</param>
internal sealed record PlatformAdministratorChangeRequest(Guid? GrantId);