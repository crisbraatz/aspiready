namespace Aspiready.Api.Features.Accounts.Grants.BeginGrant;

/// <summary>
/// The sensitive operation the person wants to confirm.
/// </summary>
/// <param name="Action">The operation: <c>totp.enable</c>, <c>totp.disable</c>, <c>recoveryKey.regenerate</c>, <c>platformAdministrator.grant</c> or <c>platformAdministrator.revoke</c>.</param>
/// <param name="ResourceId">The resource the grant is bound to, up to 128 characters. It defaults to the account id, except for the platform administrator actions, where it is required and is the target account id as a GUID.</param>
internal sealed record BeginGrantRequest(string Action, string? ResourceId);