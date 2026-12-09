namespace Aspiready.Core.Features.Invitations.Acceptance.JoinOrganization;

public sealed record JoinOrganizationResult(JoinOrganizationOutcome Outcome, Guid? OrganizationId)
{
    public static JoinOrganizationResult Invalid { get; } = new(JoinOrganizationOutcome.Invalid, OrganizationId: null);

    public static JoinOrganizationResult Expired { get; } = new(JoinOrganizationOutcome.Expired, OrganizationId: null);

    public static JoinOrganizationResult WrongAccount { get; } = new(JoinOrganizationOutcome.WrongAccount, OrganizationId: null);

    public static JoinOrganizationResult AlreadyMember { get; } = new(JoinOrganizationOutcome.AlreadyMember, OrganizationId: null);
}