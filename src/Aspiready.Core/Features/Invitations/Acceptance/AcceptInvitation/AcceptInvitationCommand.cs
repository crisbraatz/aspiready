using Microsoft.AspNetCore.Identity;

namespace Aspiready.Core.Features.Invitations.Acceptance.AcceptInvitation;

public sealed record AcceptInvitationCommand(
    Guid InvitationId,
    string TokenHash,
    Guid AccountId,
    string Name,
    string? Language,
    UserPasskeyInfo Passkey,
    string? ClientAddress,
    string? UserAgent,
    string? PreviousSessionTokenHash);