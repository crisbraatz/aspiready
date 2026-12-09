namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccountOrganizations;

public sealed record ListPlatformAccountOrganizationsResult(PlatformAccountQueryOutcome Outcome, IReadOnlyList<PlatformAccountOrganization> Items, int Page, int Total)
{
    public static ListPlatformAccountOrganizationsResult Forbidden { get; } = new(PlatformAccountQueryOutcome.NotPlatformAdministrator, [], Page: 1, Total: 0);

    public static ListPlatformAccountOrganizationsResult NotFound { get; } = new(PlatformAccountQueryOutcome.NotFound, [], Page: 1, Total: 0);
}