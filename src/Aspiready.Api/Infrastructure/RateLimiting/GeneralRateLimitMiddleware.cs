using System.Globalization;

using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

using StackExchange.Redis;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed partial class GeneralRateLimitMiddleware(
    RequestDelegate next,
    ValkeyRateLimiter limiter,
    LocalGeneralRateLimiter localLimiter,
    IConnectionMultiplexer valkey,
    SessionRateLimitAccountSource accountSource,
    IOptions<RateLimitingOptions> options,
    TimeProvider timeProvider,
    ILogger<GeneralRateLimitMiddleware> logger)
{
    private const string ApiPrefix = "/api";

    private const string OrganizationsPrefix = "/api/organizations";

    private const string OrganizationIdRouteValue = "organizationId";

    private const string AnonymousPolicy = "general-anonymous";

    private const string CeilingPolicy = "general-ceiling";

    private const string AccountPolicy = "general-account";

    private const string OrganizationPolicy = "general-organization";

    private const string UnknownClientAddress = "unknown";

    private static readonly TimeSpan ValkeyRetryDelay = TimeSpan.FromSeconds(5);

    private int _usingFallback;

    private long _valkeyRetryTicks;

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!IsCounted(context))
        {
            await next(context).ConfigureAwait(false);

            return;
        }

        Guid? accountId = accountSource.Find(context);
        IReadOnlyList<RateLimitDecision> decisions = await AcquireClientAndAccountAsync(context, accountId).ConfigureAwait(false);

        if (decisions.All(decision => decision.Allowed))
        {
            Guid? organizationId = await FindOrganizationAsync(context, accountId).ConfigureAwait(false);

            decisions = organizationId is null ? decisions : await AcquireOrganizationAsync(context, organizationId.Value).ConfigureAwait(false);
        }

        if (decisions.All(decision => decision.Allowed))
        {
            await next(context).ConfigureAwait(false);

            return;
        }

        int retryAfterSeconds = Math.Max(1, decisions.Where(decision => !decision.Allowed).Max(decision => decision.RetryAfterSeconds));
        context.Response.Headers.RetryAfter = retryAfterSeconds.ToString(CultureInfo.InvariantCulture);

        await ApiProblems.RateLimitGeneral().ExecuteAsync(context).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<RateLimitDecision>> AcquireClientAndAccountAsync(HttpContext context, Guid? accountId)
    {
        GeneralRateLimitOptions general = options.Value.General;
        CancellationToken cancellationToken = context.RequestAborted;
        string? clientAddress = ClientAddressPartition.Of(context.Connection.RemoteIpAddress);
        List<RateLimitDecision> decisions = [];

        if (accountId is null)
        {
            decisions.Add(await AcquireForClientAddressAsync(AnonymousPolicy, clientAddress, general.For(GeneralRateLimitLayer.AnonymousPerClientAddress), cancellationToken).ConfigureAwait(false));
        }
        else
        {
            RateLimitPolicyOptions account = general.For(GeneralRateLimitLayer.Account);

            async Task<RateLimitDecision?> AcquireAccountInValkeyAsync(CancellationToken token)
            {
                return await limiter.AcquireForAccountAsync(AccountPolicy, accountId.Value, account, token).ConfigureAwait(false);
            }

            RateLimitDecision accountDecision = await AcquireAsync(
                AccountPolicy,
                accountId.Value.ToString("N"),
                account,
                AcquireAccountInValkeyAsync,
                cancellationToken).ConfigureAwait(false);

            decisions.Add(accountDecision);
        }

        decisions.Add(await AcquireForClientAddressAsync(CeilingPolicy, clientAddress, general.For(GeneralRateLimitLayer.ClientAddressCeiling), cancellationToken).ConfigureAwait(false));

        return decisions;
    }

    private async Task<IReadOnlyList<RateLimitDecision>> AcquireOrganizationAsync(HttpContext context, Guid organizationId)
    {
        RateLimitPolicyOptions organization = options.Value.General.For(GeneralRateLimitLayer.Organization);

        async Task<RateLimitDecision?> AcquireOrganizationInValkeyAsync(CancellationToken token)
        {
            return await limiter.AcquireForOrganizationAsync(OrganizationPolicy, organizationId, organization, token).ConfigureAwait(false);
        }

        RateLimitDecision decision = await AcquireAsync(
            OrganizationPolicy,
            organizationId.ToString("N"),
            organization,
            AcquireOrganizationInValkeyAsync,
            context.RequestAborted).ConfigureAwait(false);

        return [decision];
    }

    private async Task<RateLimitDecision> AcquireForClientAddressAsync(string policy, string? clientAddress, RateLimitPolicyOptions policyOptions, CancellationToken cancellationToken)
    {
        Task<RateLimitDecision?> AcquireClientAddressInValkeyAsync(CancellationToken token)
        {
            return limiter.TryAcquireForClientAddressAsync(policy, clientAddress, policyOptions, token);
        }

        return await AcquireAsync(
            policy,
            clientAddress ?? UnknownClientAddress,
            policyOptions,
            AcquireClientAddressInValkeyAsync,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<RateLimitDecision> AcquireAsync(
        string policy,
        string partition,
        RateLimitPolicyOptions policyOptions,
        Func<CancellationToken, Task<RateLimitDecision?>> acquireInValkey,
        CancellationToken cancellationToken)
    {
        if (!valkey.IsConnected)
        {
            EnterFallback("Disconnected");

            return localLimiter.Acquire(policy, partition, policyOptions);
        }

        if (timeProvider.GetUtcNow().UtcTicks < Volatile.Read(ref _valkeyRetryTicks))
        {
            return localLimiter.Acquire(policy, partition, policyOptions);
        }

        try
        {
            RateLimitDecision? decision = await acquireInValkey(cancellationToken).ConfigureAwait(false);

            if (decision is null)
            {
                return localLimiter.Acquire(policy, partition, policyOptions);
            }

            LeaveFallback();

            return decision;
        }
        catch (Exception exception) when (exception is RedisException or TimeoutException)
        {
            Volatile.Write(ref _valkeyRetryTicks, (timeProvider.GetUtcNow() + ValkeyRetryDelay).UtcTicks);
            EnterFallback(exception.GetType().Name);

            return localLimiter.Acquire(policy, partition, policyOptions);
        }
    }

    private void EnterFallback(string reason)
    {
        if (Interlocked.Exchange(ref _usingFallback, 1) == 0)
        {
            LogFallbackEntered(logger, reason);
        }
    }

    private void LeaveFallback()
    {
        if (Interlocked.CompareExchange(ref _usingFallback, 0, 1) == 1)
        {
            LogFallbackLeft(logger);
        }
    }

    private static bool IsCounted(HttpContext context)
    {
        return context.Request.Path.StartsWithSegments(ApiPrefix, StringComparison.OrdinalIgnoreCase)
            && context.GetEndpoint()?.Metadata.GetMetadata<DisableRateLimitingAttribute>() is null;
    }

    private static async Task<Guid?> FindOrganizationAsync(HttpContext context, Guid? accountId)
    {
        if (accountId is null
            || !context.Request.Path.StartsWithSegments(OrganizationsPrefix, StringComparison.OrdinalIgnoreCase)
            || !Guid.TryParse(context.GetRouteValue(OrganizationIdRouteValue)?.ToString(), out Guid organizationId))
        {
            return null;
        }

        PlatformDbContext platform = context.RequestServices.GetRequiredService<PlatformDbContext>();
        OrganizationAccessLevel level = await OrganizationAccess.ResolveForMembersAsync(platform, accountId.Value, organizationId, context.RequestAborted).ConfigureAwait(false);

        return level is OrganizationAccessLevel.Member or OrganizationAccessLevel.Administrator ? organizationId : null;
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "General rate limits use in-memory per-instance counters: Valkey is unreachable ({Reason}).")]
    private static partial void LogFallbackEntered(ILogger logger, string reason);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "General rate limits use Valkey counters again.")]
    private static partial void LogFallbackLeft(ILogger logger);
}