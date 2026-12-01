namespace Aspiready.Api.Infrastructure;

internal sealed class ForwardedHeadersSettings
{
    public const string SectionName = "ForwardedHeaders";

    public List<string> KnownNetworks { get; } = [];

    public int ForwardLimit { get; set; } = 1;
}