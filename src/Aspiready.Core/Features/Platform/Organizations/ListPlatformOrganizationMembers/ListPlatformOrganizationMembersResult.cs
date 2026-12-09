namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizationMembers;

public sealed record ListPlatformOrganizationMembersResult(PlatformOrganizationQueryOutcome Outcome, IReadOnlyList<PlatformOrganizationMember> Items, int Page, int Total)
{
    public static ListPlatformOrganizationMembersResult Forbidden { get; } = new(PlatformOrganizationQueryOutcome.NotPlatformAdministrator, [], Page: 1, Total: 0);

    public static ListPlatformOrganizationMembersResult NotFound { get; } = new(PlatformOrganizationQueryOutcome.NotFound, [], Page: 1, Total: 0);
}