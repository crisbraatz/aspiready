using Aspiready.Api.Infrastructure.RateLimiting;

using StackExchange.Redis;

namespace Aspiready.Api.Features.Accounts.Recovery;

internal static class RecoveryDeliveryLimit
{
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