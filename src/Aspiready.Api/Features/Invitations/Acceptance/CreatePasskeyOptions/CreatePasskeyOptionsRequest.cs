namespace Aspiready.Api.Features.Invitations.Acceptance.CreatePasskeyOptions;

/// <summary>
/// The name the invitee typed on the first step.
/// </summary>
/// <param name="Name">The display name of the new account. It is trimmed and must have 1 to 100 characters.</param>
internal sealed record CreatePasskeyOptionsRequest(string Name);