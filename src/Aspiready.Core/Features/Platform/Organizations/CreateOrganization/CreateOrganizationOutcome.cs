namespace Aspiready.Core.Features.Platform.Organizations.CreateOrganization;

public enum CreateOrganizationOutcome
{
    Created,
    NotPlatformAdministrator,
    MultipleNotAllowed,
    NameTaken,
}