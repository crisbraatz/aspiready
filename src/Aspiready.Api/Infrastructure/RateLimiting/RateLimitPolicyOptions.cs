namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class RateLimitPolicyOptions
{
    public int PermitLimit { get; set; } = 10;

    public TimeSpan Window { get; set; } = TimeSpan.FromMinutes(15);
}