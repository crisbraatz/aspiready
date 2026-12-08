namespace Aspiready.Core.Features.Platform.Organizations.ListPlatformOrganizations;

public sealed record PlatformOrganizationSummary(
    Guid OrganizationId,
    string? Name,
    PlatformOrganizationStatus Status,
    string? ResponsibleEmail,
    bool InvitationManageable,
    string DatabaseName,
    Guid? LogoVersion,
    DateTimeOffset CreatedAt);