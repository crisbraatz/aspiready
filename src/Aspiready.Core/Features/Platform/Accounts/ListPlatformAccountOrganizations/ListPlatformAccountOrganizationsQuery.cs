namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccountOrganizations;

public sealed record ListPlatformAccountOrganizationsQuery(Guid AccountId, Guid TargetAccountId, int Page);