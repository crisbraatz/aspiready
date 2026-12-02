using System.Net;

using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Api.Infrastructure;

[Trait("Category", "Integration")]
public sealed class DataProtectionTests : IAsyncLifetime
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
    public async Task KeysAreStoredInThePlatformDatabase()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi();
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);

            using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
            PlatformDbContext platform = PlatformData.Open(fixture);
            await using (platform.ConfigureAwait(true))
            {
                Assert.True(await platform.DataProtectionKeys.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true) >= 1);
            }
        }
    }

    [Fact]
    public async Task ACookieIssuedByOneInstanceIsAcceptedByAnotherInstanceSharingTheKeyRing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory first = fixture.CreateApi();
        await using (first.ConfigureAwait(true))
        {
            using ApiSession firstSession = new(first);
            using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(firstSession, seeded.Token).ConfigureAwait(true);
            string cookie = firstSession.CookieValue("__Host-aspiready-invitation")!;

            ApiFactory second = fixture.CreateApi();
            await using (second.ConfigureAwait(true))
            {
                using ApiSession secondSession = new(second);
                secondSession.AddCookie("__Host-aspiready-invitation", cookie);

                using HttpResponseMessage current = await secondSession.GetAsync("/api/invitations/current").ConfigureAwait(true);

                Assert.Equal(HttpStatusCode.OK, current.StatusCode);
            }
        }
    }
}