namespace Aspiready.Core.Features.Platform.Organizations;

public enum OrganizationStatusChangeOutcome
{
    Succeeded,
    Forbidden,
    NotFound,
    VersionMismatch,
    NotActive,
    NotSuspended,
}