using Aspiready.Core.Infrastructure.Storage;

namespace Aspiready.Core.Features.Organizations.Logo.GetOrganizationLogo;

public sealed record GetOrganizationLogoResult(GetOrganizationLogoOutcome Outcome, StoredObject? Image, string? ContentType)
{
    public static GetOrganizationLogoResult NotFound { get; } = new(GetOrganizationLogoOutcome.NotFound, Image: null, ContentType: null);

    public static GetOrganizationLogoResult StorageUnavailable { get; } = new(GetOrganizationLogoOutcome.StorageUnavailable, Image: null, ContentType: null);
}