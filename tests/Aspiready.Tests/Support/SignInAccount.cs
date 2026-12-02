using System.Net;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Support;

internal sealed class SignInAccount : IDisposable
{
    private SignInAccount(Guid accountId, SoftwareAuthenticator authenticator)
    {
        AccountId = accountId;
        Authenticator = authenticator;
    }

    public Guid AccountId { get; }

    public SoftwareAuthenticator Authenticator { get; }

    public static async Task<SignInAccount> CreateAsync(IntegrationFixture fixture, ApiFactory api)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(api);

        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(false);
        SoftwareAuthenticator authenticator = new();

        using (ApiSession session = new(api))
        {
            using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(false);
            Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);

            string options = await InvitationFlow.CreateOptionsAsync(session, "Ana Installer").ConfigureAwait(false);
            using HttpResponseMessage accepted = await InvitationFlow.AcceptAsync(session, "Ana Installer", authenticator.Create(options)).ConfigureAwait(false);
            Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        }

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Guid accountId = await platform.Users.Select(account => account.Id).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            _ = await platform.DeviceSessions.ExecuteDeleteAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
            _ = await platform.AuditEntries.Where(entry => entry.Action == AuditActions.SignedIn).ExecuteDeleteAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return new SignInAccount(accountId, authenticator);
        }
    }

    public void Dispose()
    {
        Authenticator.Dispose();
    }
}