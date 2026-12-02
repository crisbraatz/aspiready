using System.Text.Json;

namespace Aspiready.Api.Features.Accounts.Grants.BeginGrant;

/// <summary>
/// The grant that was started and the passkey options that continue the ceremony.
/// </summary>
/// <param name="GrantId">The id to send with the following steps and with the operation itself.</param>
/// <param name="PasskeyOptions">The WebAuthn request options, restricted to the passkeys of the signed-in account. The browser passes them to <c>PublicKeyCredential.parseRequestOptionsFromJSON</c>.</param>
internal sealed record BeginGrantResponse(Guid GrantId, JsonElement PasskeyOptions);