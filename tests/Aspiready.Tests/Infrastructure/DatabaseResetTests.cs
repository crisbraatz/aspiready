namespace Aspiready.Tests.Infrastructure;

[Trait("Category", "Integration")]
public sealed class DatabaseResetTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task FirstProbeStartsEmpty()
    {
        await AssertEmptyThenInsertAsync();
    }

    [Fact]
    public async Task SecondProbeStartsEmpty()
    {
        await AssertEmptyThenInsertAsync();
    }

    private static async Task AssertEmptyThenInsertAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, "CREATE TABLE IF NOT EXISTS public.reset_probe (id uuid PRIMARY KEY)", cancellationToken).ConfigureAwait(true);

        long rows = await Sql.ScalarAsync<long>(fixture.PlatformConnectionString, "SELECT count(*) FROM public.reset_probe", cancellationToken).ConfigureAwait(true);

        Assert.Equal(0, rows);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"INSERT INTO public.reset_probe (id) VALUES ('{Guid.CreateVersion7()}')", cancellationToken).ConfigureAwait(true);
    }
}