using Aspiready.Api.Infrastructure.RateLimiting;
using Aspiready.Core.Features.Accounts.Recovery;

using StackExchange.Redis;

namespace Aspiready.Api.Features.Accounts.Recovery;

internal sealed class RecoveryDeliveryLimit(ValkeyRateLimiter limiter) : IRecoveryDeliveryLimiter
{
    public Task<RecoveryDeliveryDecision> DecideAsync(string emailHash, CancellationToken cancellationToken)
    {
        return DecideAsync(limiter, emailHash, cancellationToken);
    }

    public static async Task<RecoveryDeliveryDecision> DecideAsync(ValkeyRateLimiter limiter, string emailHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(limiter);

        try
        {
            RateLimitDecision decision = await limiter.AcquireForEmailAsync(RateLimitPolicies.RecoveryEmail, emailHash, cancellationToken).ConfigureAwait(false);

            return decision.Allowed ? RecoveryDeliveryDecision.Allowed : RecoveryDeliveryDecision.Withheld;
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            return RecoveryDeliveryDecision.Unavailable;
        }
    }
}