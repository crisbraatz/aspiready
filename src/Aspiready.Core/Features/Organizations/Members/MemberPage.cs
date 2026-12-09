namespace Aspiready.Core.Features.Organizations.Members;

public sealed record MemberPage(MemberQueryOutcome Outcome, IReadOnlyList<MemberSummary> Items, int Page, int Total, MembershipRole? ViewerRole)
{
    public static MemberPage OrganizationNotFound(int page)
    {
        return new MemberPage(MemberQueryOutcome.OrganizationNotFound, [], page, Total: 0, ViewerRole: null);
    }

    public static MemberPage Forbidden(int page)
    {
        return new MemberPage(MemberQueryOutcome.Forbidden, [], page, Total: 0, ViewerRole: null);
    }
}