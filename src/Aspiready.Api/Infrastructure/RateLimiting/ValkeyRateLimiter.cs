using Aspiready.Core.Common.Security;

using Microsoft.Extensions.Options;

using StackExchange.Redis;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class ValkeyRateLimiter(IConnectionMultiplexer valkey, ClientAddressHasher addressHasher, IOptions<RateLimitingOptions> options)
{
    private const string KeyPrefix = "ratelimit";

    private const string ClientAddressPartition = "client";

    private const string AccountPartition = "account";

    private const string EmailPartition = "email";

    private const string OrganizationPartition = "organization";

    private const string Script = """
        local count = redis.call('INCR', KEYS[1])
        redis.call('EXPIRE', KEYS[1], ARGV[1], 'NX')
        return {count, redis.call('TTL', KEYS[1])}
        """;

    public async Task<RateLimitDecision> AcquireForClientAddressAsync(string policy, string? clientAddress, CancellationToken cancellationToken)
    {
        string clientHash = await addressHasher.HashAsync(clientAddress, cancellationToken).ConfigureAwait(false);

        return await AcquireAsync(policy, ClientAddressPartition, clientHash, options.Value.For(policy), cancellationToken).ConfigureAwait(false);
    }

    public async Task<RateLimitDecision?> TryAcquireForClientAddressAsync(string policy, string? clientAddress, RateLimitPolicyOptions policyOptions, CancellationToken cancellationToken)
    {
        string? clientHash = await addressHasher.TryHashAsync(clientAddress, cancellationToken).ConfigureAwait(false);

        return clientHash is null ? null : await AcquireAsync(policy, ClientAddressPartition, clientHash, policyOptions, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RateLimitDecision> AcquireForAccountAsync(string policy, Guid accountId, CancellationToken cancellationToken)
    {
        return await AcquireForAccountAsync(policy, accountId, options.Value.For(policy), cancellationToken).ConfigureAwait(false);
    }

    public async Task<RateLimitDecision> AcquireForAccountAsync(string policy, Guid accountId, RateLimitPolicyOptions policyOptions, CancellationToken cancellationToken)
    {
        string accountHash = TokenHasher.Hash(accountId.ToString("N"));

        return await AcquireAsync(policy, AccountPartition, accountHash, policyOptions, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RateLimitDecision> AcquireForOrganizationAsync(string policy, Guid organizationId, CancellationToken cancellationToken)
    {
        return await AcquireForOrganizationAsync(policy, organizationId, options.Value.For(policy), cancellationToken).ConfigureAwait(false);
    }

    public async Task<RateLimitDecision> AcquireForOrganizationAsync(string policy, Guid organizationId, RateLimitPolicyOptions policyOptions, CancellationToken cancellationToken)
    {
        string organizationHash = TokenHasher.Hash(organizationId.ToString("N"));

        return await AcquireAsync(policy, OrganizationPartition, organizationHash, policyOptions, cancellationToken).ConfigureAwait(false);
    }

    public async Task<RateLimitDecision> AcquireForEmailAsync(string policy, string emailHash, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(emailHash);

        return await AcquireAsync(policy, EmailPartition, emailHash, options.Value.For(policy), cancellationToken).ConfigureAwait(false);
    }

    private async Task<RateLimitDecision> AcquireAsync(string policy, string partition, string partitionHash, RateLimitPolicyOptions policyOptions, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrEmpty(policy);

        int windowSeconds = (int)Math.Ceiling(policyOptions.Window.TotalSeconds);
        RedisKey key = $"{KeyPrefix}:{policy}:{partition}:{partitionHash}";

        RedisResult result = await valkey.GetDatabase()
            .ScriptEvaluateAsync(Script, [key], [windowSeconds])
            .WaitAsync(options.Value.CommandTimeout, cancellationToken)
            .ConfigureAwait(false);

        RedisResult[] values = (RedisResult[])result!;
        long count = (long)values[0];
        long timeToLive = (long)values[1];

        return new RateLimitDecision(count <= policyOptions.PermitLimit, timeToLive > 0 ? (int)timeToLive : windowSeconds);
    }
}