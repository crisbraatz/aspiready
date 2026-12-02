using Aspiready.Core.Common.Security;

using Microsoft.Extensions.Options;

using StackExchange.Redis;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class ValkeyRateLimiter(IConnectionMultiplexer valkey, ClientAddressHasher addressHasher, IOptions<RateLimitingOptions> options)
{
    private const string KeyPrefix = "ratelimit";

    private const string Script = """
        local count = redis.call('INCR', KEYS[1])
        redis.call('EXPIRE', KEYS[1], ARGV[1], 'NX')
        return {count, redis.call('TTL', KEYS[1])}
        """;

    public async Task<RateLimitDecision> AcquireAsync(string policy, string? clientAddress, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(policy);

        RateLimitingOptions settings = options.Value;
        RateLimitPolicyOptions policyOptions = settings.For(policy);
        int windowSeconds = (int)Math.Ceiling(policyOptions.Window.TotalSeconds);

        string clientHash = await addressHasher.HashAsync(clientAddress, cancellationToken).ConfigureAwait(false);
        RedisKey key = $"{KeyPrefix}:{policy}:{clientHash}";

        RedisResult result = await valkey.GetDatabase()
            .ScriptEvaluateAsync(Script, [key], [windowSeconds])
            .WaitAsync(settings.CommandTimeout, cancellationToken)
            .ConfigureAwait(false);

        RedisResult[] values = (RedisResult[])result!;
        long count = (long)values[0];
        long timeToLive = (long)values[1];

        return new RateLimitDecision(count <= policyOptions.PermitLimit, timeToLive > 0 ? (int)timeToLive : windowSeconds);
    }
}