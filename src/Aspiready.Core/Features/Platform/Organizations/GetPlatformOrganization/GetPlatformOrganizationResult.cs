namespace Aspiready.Core.Features.Platform.Organizations.GetPlatformOrganization;

public sealed record GetPlatformOrganizationResult(PlatformOrganizationQueryOutcome Outcome, PlatformOrganizationDetail? Detail)
{
    public static GetPlatformOrganizationResult Forbidden { get; } = new(PlatformOrganizationQueryOutcome.NotPlatformAdministrator, Detail: null);

    public static GetPlatformOrganizationResult NotFound { get; } = new(PlatformOrganizationQueryOutcome.NotFound, Detail: null);
}