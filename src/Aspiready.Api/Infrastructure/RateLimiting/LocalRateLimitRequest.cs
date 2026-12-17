namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed record LocalRateLimitRequest(string Key, RateLimitPolicyOptions Options);