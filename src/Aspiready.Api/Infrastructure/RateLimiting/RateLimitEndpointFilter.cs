using System.Globalization;

using StackExchange.Redis;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed partial class RateLimitEndpointFilter(string policy, ValkeyRateLimiter limiter, ILogger<RateLimitEndpointFilter> logger) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        HttpContext httpContext = context.HttpContext;
        RateLimitDecision decision;

        try
        {
            decision = await limiter.AcquireAsync(policy, httpContext.Connection.RemoteIpAddress?.ToString(), httpContext.RequestAborted).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            LogUnavailable(logger, policy, exception.GetType().Name);

            return ApiProblems.RateLimitUnavailable();
        }

        if (decision.Allowed)
        {
            return await next(context).ConfigureAwait(false);
        }

        httpContext.Response.Headers.RetryAfter = decision.RetryAfterSeconds.ToString(CultureInfo.InvariantCulture);

        return ApiProblems.RateLimitExceeded();
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "Rate limit policy {Policy} could not reach Valkey ({ExceptionType}); answering 503.")]
    private static partial void LogUnavailable(ILogger logger, string policy, string exceptionType);
}