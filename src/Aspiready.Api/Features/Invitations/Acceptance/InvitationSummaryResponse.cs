namespace Aspiready.Api.Features.Invitations.Acceptance;

/// <summary>
/// The invitation that is being accepted.
/// </summary>
/// <param name="Email">The e-mail address the invitation was sent to. It cannot be changed by the invitee.</param>
/// <param name="ExpiresAt">When the invitation stops being valid.</param>
/// <param name="Kind">Either <c>installer</c> (the first administrator of the installation) or <c>organization</c> (the administrator of an organization).</param>
/// <param name="OrganizationName">The name of the organization the invitation is for. Null for the installer invitation.</param>
/// <param name="AccountExists">Whether the e-mail address already has an account, so the person signs in and joins instead of creating one. Always false for the installer invitation.</param>
internal sealed record InvitationSummaryResponse(string Email, DateTimeOffset ExpiresAt, string Kind, string? OrganizationName, bool AccountExists);