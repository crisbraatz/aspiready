namespace Aspiready.Api.Features.Accounts.Grants.BeginGrant;

/// <summary>
/// The sensitive operation the person wants to confirm.
/// </summary>
/// <param name="Action">The operation: <c>totp.enable</c> or <c>totp.disable</c>.</param>
/// <param name="ResourceId">The resource the grant is bound to, up to 128 characters. It defaults to the account id.</param>
internal sealed record BeginGrantRequest(string Action, string? ResourceId);