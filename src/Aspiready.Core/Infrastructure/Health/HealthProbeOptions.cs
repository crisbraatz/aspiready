namespace Aspiready.Core.Infrastructure.Health;

public sealed class HealthProbeOptions
{
    public const string SectionName = "HealthProbe";

    public string StatusFilePath { get; set; } = Path.Combine(Path.GetTempPath(), "aspiready-health.json");

    public TimeSpan MaxAge { get; set; } = TimeSpan.FromSeconds(60);

    public TimeSpan PublishPeriod { get; set; } = TimeSpan.FromSeconds(15);
}