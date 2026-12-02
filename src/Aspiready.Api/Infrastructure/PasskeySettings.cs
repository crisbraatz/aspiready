namespace Aspiready.Api.Infrastructure;

internal sealed class PasskeySettings
{
    public const string SectionName = "Passkeys";

    public string ServerDomain { get; set; } = string.Empty;
}