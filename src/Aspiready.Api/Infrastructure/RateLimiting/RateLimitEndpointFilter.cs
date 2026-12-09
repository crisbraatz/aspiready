using System.Globalization;

using StackExchange.Redis;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed partial class RateLimitEndpointFilter(
    string policy,
    RateLimitPartitions partitions,
    ValkeyRateLimiter limiter,
    IReadOnlyList<IRateLimitAccountSource> accountSources,
    IRateLimitOrganizationSource organizationSource,
    ILogger<RateLimitEndpointFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        HttpContext httpContext = context.HttpContext;
        IReadOnlyList<RateLimitDecision> decisions;

        try
        {
            decisions = await AcquireAsync(httpContext).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            LogUnavailable(logger, policy, exception.GetType().Name);

            return ApiProblems.RateLimitUnavailable();
        }

        if (decisions.All(decision => decision.Allowed))
        {
            return await next(context).ConfigureAwait(false);
        }

        int retryAfterSeconds = decisions.Where(decision => !decision.Allowed).Max(decision => decision.RetryAfterSeconds);
        httpContext.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

        return ApiProblems.RateLimitExceeded();
    }

    private async Task<IReadOnlyList<RateLimitDecision>> AcquireAsync(HttpContext httpContext)
    {
        List<RateLimitDecision> decisions = [];

        if (partitions.HasFlag(RateLimitPartitions.ClientAddress))
        {
            decisions.Add(await limiter.AcquireForClientAddressAsync(policy, httpContext.Connection.RemoteIpAddress?.ToString(), httpContext.RequestAborted).ConfigureAwait(false));
        }

        Guid? accountId = partitions.HasFlag(RateLimitPartitions.Account) ? FindAccount(httpContext) : null;

        if (accountId is not null)
        {
            decisions.Add(await limiter.AcquireForAccountAsync(policy, accountId.Value, httpContext.RequestAborted).ConfigureAwait(false));
        }

        Guid? organizationId = partitions.HasFlag(RateLimitPartitions.Organization) ? await organizationSource.FindAsync(httpContext, httpContext.RequestAborted).ConfigureAwait(false) : null;

        if (organizationId is not null)
        {
            decisions.Add(await limiter.AcquireForOrganizationAsync(policy, organizationId.Value, httpContext.RequestAborted).ConfigureAwait(false));
        }

        return decisions;
    }

    private Guid? FindAccount(HttpContext httpContext)
    {
        return accountSources.Select(source => source.Find(httpContext)).FirstOrDefault(accountId => accountId is not null);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Rate limit policy {Policy} could not reach Valkey ({ExceptionType}); answering 503.")]
    private static partial void LogUnavailable(ILogger logger, string policy, string exceptionType);
}