using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Tests.Infrastructure;

internal static class PlatformData
{
    private const string OutgoingSql = "SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes";

    private const string IncomingSql = "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes";

    private const string MessageStoreExistsSql = "SELECT to_regclass('wolverine.wolverine_outgoing_envelopes') IS NOT NULL";

    private const string InFlightIncomingSql = "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE status = 'Incoming'";

    private const string ScheduledIncomingSql = "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE status = 'Scheduled'";

    public static PlatformDbContext Open(IntegrationFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        return new PlatformDbContext(PlatformDbContextOptions.Create(fixture.PlatformConnectionString));
    }

    public static async Task<long> OutgoingEnvelopesAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, OutgoingSql, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<long> IncomingEnvelopesAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, IncomingSql, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<long> ScheduledIncomingEnvelopesAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        return await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, ScheduledIncomingSql, cancellationToken).ConfigureAwait(false);
    }

    public static async Task<long> InFlightMessagesAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        bool exists = await Sql.ScalarAsync<bool>(fixture.PlatformConnectionString, MessageStoreExistsSql, cancellationToken).ConfigureAwait(false);

        if (!exists)
        {
            return 0;
        }

        long outgoing = await OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(false);
        long incoming = await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, InFlightIncomingSql, cancellationToken).ConfigureAwait(false);

        return outgoing + incoming;
    }
}