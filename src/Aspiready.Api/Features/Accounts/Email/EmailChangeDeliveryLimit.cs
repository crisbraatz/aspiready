using Aspiready.Api.Infrastructure.RateLimiting;

using StackExchange.Redis;

namespace Aspiready.Api.Features.Accounts.Email;

internal static class EmailChangeDeliveryLimit
{
    public static async Task<EmailChangeDeliveryDecision> DecideAsync(ValkeyRateLimiter limiter, string emailHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(limiter);

        try
        {
            RateLimitDecision decision = await limiter.AcquireForEmailAsync(RateLimitPolicies.EmailChangeEmail, emailHash, cancellationToken).ConfigureAwait(false);

            return decision.Allowed ? EmailChangeDeliveryDecision.Allowed : EmailChangeDeliveryDecision.Withheld;
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            return EmailChangeDeliveryDecision.Unavailable;
        }
    }
}