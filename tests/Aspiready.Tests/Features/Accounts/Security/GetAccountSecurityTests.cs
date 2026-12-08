using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Security;

[Trait("Category", "Integration")]
public sealed class GetAccountSecurityTests : IAsyncLifetime
{
    private const string Path = "/api/account/security";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheSummaryShowsTheNameTheEmailAndWhetherTotpIsOn()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "security-summary@example.test").ConfigureAwait(true);
        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, started).ConfigureAwait(true);

        using HttpResponseMessage without = await session.GetAsync(Path).ConfigureAwait(true);
        _ = await TotpSeed.EnableAsync(api.Services, accountId).ConfigureAwait(true);
        using HttpResponseMessage with = await session.GetAsync(Path).ConfigureAwait(true);

        using JsonDocument first = JsonDocument.Parse(await without.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument second = JsonDocument.Parse(await with.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(HttpStatusCode.OK, without.StatusCode);
        Assert.Equal("no-store", without.Headers.CacheControl?.ToString());
        Assert.Equal("Totp Person", first.RootElement.GetProperty("name").GetString());
        Assert.Equal("security-summary@example.test", first.RootElement.GetProperty("email").GetString());
        Assert.False(first.RootElement.GetProperty("totpEnabled").GetBoolean());
        Assert.True(second.RootElement.GetProperty("totpEnabled").GetBoolean());
        Assert.False(first.RootElement.GetProperty("isPlatformAdministrator").GetBoolean());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheSummaryTellsWhetherTheAccountIsAPlatformAdministrator(bool platformAdministrator)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "security-platform@example.test", platformAdministrator).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(platformAdministrator, body.RootElement.GetProperty("isPlatformAdministrator").GetBoolean());
    }

    [Fact]
    public async Task TheSummaryShowsWhenTheRecoveryKeyWasCreatedAndWhetherItWasAcknowledged()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services, "security-key@example.test").ConfigureAwait(true);
        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, started).ConfigureAwait(true);
        using HttpResponseMessage without = await session.GetAsync(Path).ConfigureAwait(true);
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"AspNetUsers\" SET \"RecoveryKeyCreatedAt\" = '2026-11-30T10:00:00Z' WHERE \"Id\" = '{accountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);
        using HttpResponseMessage created = await session.GetAsync(Path).ConfigureAwait(true);
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"AspNetUsers\" SET \"RecoveryKeyAcknowledgedAt\" = '2026-11-30T11:00:00Z' WHERE \"Id\" = '{accountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);
        using HttpResponseMessage acknowledged = await session.GetAsync(Path).ConfigureAwait(true);

        using JsonDocument first = JsonDocument.Parse(await without.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument second = JsonDocument.Parse(await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        using JsonDocument third = JsonDocument.Parse(await acknowledged.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Equal(JsonValueKind.Null, first.RootElement.GetProperty("recoveryKeyCreatedAt").ValueKind);
        Assert.False(first.RootElement.GetProperty("recoveryKeyAcknowledged").GetBoolean());
        Assert.Equal(new DateTimeOffset(2026, 11, 30, 10, 0, 0, TimeSpan.Zero), second.RootElement.GetProperty("recoveryKeyCreatedAt").GetDateTimeOffset());
        Assert.False(second.RootElement.GetProperty("recoveryKeyAcknowledged").GetBoolean());
        Assert.True(third.RootElement.GetProperty("recoveryKeyAcknowledged").GetBoolean());
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync(Path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }
}