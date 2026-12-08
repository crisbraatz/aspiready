namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizations;

public sealed record ListPlatformOrganizationsResult(
    ListPlatformOrganizationsOutcome Outcome,
    IReadOnlyList<PlatformOrganizationSummary> Items,
    int Page,
    int PageSize,
    int Total,
    bool AllowMultiple)
{
    public static ListPlatformOrganizationsResult Forbidden { get; } = new(ListPlatformOrganizationsOutcome.NotPlatformAdministrator, [], Page: 1, PageSize: ListPlatformOrganizationsHandler.DefaultPageSize, Total: 0, AllowMultiple: false);
}