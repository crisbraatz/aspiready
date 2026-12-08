namespace Aspiready.Core.Features.Organizations;

public sealed class OrganizationOptions
{
    public const string SectionName = "Organizations";

    public const string AllowMultipleSetting = "Organizations__AllowMultiple";

    public bool AllowMultiple { get; set; }
}