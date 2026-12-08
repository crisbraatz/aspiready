namespace Aspiready.Core.Features.Organizations.Details.GetOrganization;

public sealed record GetOrganizationResult(GetOrganizationOutcome Outcome, string? Name, OrganizationStatus Status, Guid? LogoVersion, bool Ready, uint Version)
{
    public static GetOrganizationResult NotFound { get; } = new(GetOrganizationOutcome.NotFound, Name: null, OrganizationStatus.NeedsConfiguration, LogoVersion: null, Ready: false, Version: 0);

    public static GetOrganizationResult Forbidden { get; } = new(GetOrganizationOutcome.Forbidden, Name: null, OrganizationStatus.NeedsConfiguration, LogoVersion: null, Ready: false, Version: 0);
}