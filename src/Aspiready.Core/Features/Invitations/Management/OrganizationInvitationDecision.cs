namespace Aspiready.Core.Features.Invitations.Management;

public sealed record OrganizationInvitationDecision(InvitationManagementOutcome Outcome, Invitation? Latest, bool DatabaseReady);