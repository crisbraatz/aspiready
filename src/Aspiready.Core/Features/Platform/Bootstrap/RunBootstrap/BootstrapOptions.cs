namespace Aspiready.Core.Features.Platform.Bootstrap.RunBootstrap;

public sealed class BootstrapOptions
{
    public const string SectionName = "Bootstrap";

    public string? InstallerEmail { get; set; }

    public string InstallerLanguage { get; set; } = string.Empty;
}