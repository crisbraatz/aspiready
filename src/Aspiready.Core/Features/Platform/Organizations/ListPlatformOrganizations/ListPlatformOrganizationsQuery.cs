namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizations;

public sealed record ListPlatformOrganizationsQuery(Guid AccountId, int Page, int PageSize);