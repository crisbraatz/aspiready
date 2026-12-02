namespace Aspiready.Api.Features.Invitations.Acceptance;

/// <summary>
/// The invitation that is being accepted.
/// </summary>
/// <param name="Email">The e-mail address the invitation was sent to. It cannot be changed by the invitee.</param>
/// <param name="ExpiresAt">When the invitation stops being valid.</param>
internal sealed record InvitationSummaryResponse(string Email, DateTimeOffset ExpiresAt);