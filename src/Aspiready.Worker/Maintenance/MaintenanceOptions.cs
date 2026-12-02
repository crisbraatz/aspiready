namespace Aspiready.Worker.Maintenance;

internal sealed class MaintenanceOptions
{
    public const string SectionName = "Maintenance";

    public TimeSpan PurgeInterval { get; set; } = TimeSpan.FromMinutes(15);
}