namespace Aspiready.Core.Features.Organizations.Settings.RenameOrganization;

public enum RenameOrganizationOutcome
{
    Renamed,
    NotFound,
    Forbidden,
    VersionMismatch,
    NameTaken,
}