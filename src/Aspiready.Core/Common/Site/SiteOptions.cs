namespace Aspiready.Core.Common.Site;

public sealed class SiteOptions
{
    public const string SectionName = "Site";

    public Uri PublicUrl { get; set; } = new("https://localhost");
}