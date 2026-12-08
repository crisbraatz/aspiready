namespace Aspiready.Core.Features.Organizations.Logo.UploadOrganizationLogo;

public sealed record UploadOrganizationLogoResult(UploadOrganizationLogoOutcome Outcome, Guid? LogoVersion)
{
    public static UploadOrganizationLogoResult Of(UploadOrganizationLogoOutcome outcome)
    {
        return new UploadOrganizationLogoResult(outcome, LogoVersion: null);
    }
}