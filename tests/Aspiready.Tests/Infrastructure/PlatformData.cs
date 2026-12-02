using Aspiready.Core.Infrastructure.Persistence;

namespace Aspiready.Tests.Infrastructure;

internal static class PlatformData
{
    private const string OutgoingSql = "SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes";

    private const string IncomingSql = "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes";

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
}