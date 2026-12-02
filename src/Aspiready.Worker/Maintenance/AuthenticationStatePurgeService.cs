using Aspiready.Core.Features.Accounts.Maintenance.PurgeExpiredAuthenticationState;

using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Worker.Maintenance;

internal sealed partial class AuthenticationStatePurgeService(
    IServiceScopeFactory scopeFactory,
    IOptions<MaintenanceOptions> options,
    TimeProvider timeProvider,
    ILogger<AuthenticationStatePurgeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(options.Value.PurgeInterval, timeProvider);

        do
        {
            await PurgeAsync(stoppingToken).ConfigureAwait(false);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task PurgeAsync(CancellationToken cancellationToken)
    {
        try
        {
            AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
            await using (scope.ConfigureAwait(false))
            {
                IMessageBus bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();

                _ = await bus.InvokeAsync<PurgeExpiredAuthenticationStateResult>(new PurgeExpiredAuthenticationStateCommand(), cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPurgeFailed(logger, exception.GetType().Name);
        }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "Purging expired authentication state failed ({ExceptionType}); retrying at the next interval.")]
    private static partial void LogPurgeFailed(ILogger logger, string exceptionType);
}