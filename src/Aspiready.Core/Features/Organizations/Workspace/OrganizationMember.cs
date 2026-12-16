namespace Aspiready.Core.Features.Organizations.Workspace;

public sealed record OrganizationMember
{
    internal OrganizationMember(Guid accountId, Guid organizationId, MembershipRole role)
    {
        AccountId = accountId;
        OrganizationId = organizationId;
        Role = role;
    }

    public Guid AccountId { get; }

    public Guid OrganizationId { get; }

    public MembershipRole Role { get; }

    public bool IsAdministrator => Role == MembershipRole.Administrator;
}