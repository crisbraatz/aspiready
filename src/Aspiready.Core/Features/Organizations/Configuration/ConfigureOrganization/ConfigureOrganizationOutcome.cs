namespace Aspiready.Core.Features.Organizations.Configuration.ConfigureOrganization;

public enum ConfigureOrganizationOutcome
{
    Configured,
    NotFound,
    Forbidden,
    Preparing,
    AlreadyConfigured,
    NameTaken,
}