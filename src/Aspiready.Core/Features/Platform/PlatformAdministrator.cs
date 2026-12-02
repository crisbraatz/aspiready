namespace Aspiready.Core.Features.Platform;

public sealed class PlatformAdministrator
{
    public Guid AccountId { get; set; }

    public DateTimeOffset GrantedAt { get; set; }
}