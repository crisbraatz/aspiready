namespace Aspiready.Core.Features.Organizations.Members;

public sealed record MemberDetailResult(MemberQueryOutcome Outcome, MemberDetail? Member, MembershipRole? ViewerRole)
{
    public static MemberDetailResult OrganizationNotFound { get; } = new(MemberQueryOutcome.OrganizationNotFound, Member: null, ViewerRole: null);

    public static MemberDetailResult MembershipNotFound { get; } = new(MemberQueryOutcome.MembershipNotFound, Member: null, ViewerRole: null);
}