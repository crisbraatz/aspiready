namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed record RateLimitDecision(bool Allowed, int RetryAfterSeconds);