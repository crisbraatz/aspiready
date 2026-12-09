namespace Aspiready.Core.Features.Platform.Organizations.GetPlatformOrganization;

public sealed record PlatformOrganizationDetail(
    Guid OrganizationId,
    string? Name,
    PlatformOrganizationStatus Status,
    string? ResponsibleEmail,
    bool InvitationManageable,
    string DatabaseName,
    Guid? LogoVersion,
    DateTimeOffset CreatedAt,
    uint Version);