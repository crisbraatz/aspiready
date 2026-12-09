using System.Net;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Accounts;

[Trait("Category", "Integration")]
public sealed class PlatformAdministratorConcurrencyTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await PlatformAccountChangeContract.InitializeAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TwoAdministratorsBlockingEachOtherAtOnceLeaveExactlyOneActive()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "first-admin@example.test", name: "Ana First").ConfigureAwait(true);
        using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "second-admin@example.test", name: "Sara Second").ConfigureAwait(true);
        string firstVersion = PlatformAccountChangeSupport.IfMatch(await PlatformAccountChangeSupport.ReadAsync(fixture, first.AccountId).ConfigureAwait(true));
        string secondVersion = PlatformAccountChangeSupport.IfMatch(await PlatformAccountChangeSupport.ReadAsync(fixture, second.AccountId).ConfigureAwait(true));

        HttpResponseMessage[] responses = await Task.WhenAll(
            PlatformAccountChangeSupport.BlockAsync(first.Session, second.AccountId, secondVersion),
            PlatformAccountChangeSupport.BlockAsync(second.Session, first.AccountId, firstVersion)).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, responses.Count(response => response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.Conflict));
            Account a = await PlatformAccountChangeSupport.ReadAsync(fixture, first.AccountId).ConfigureAwait(true);
            Account b = await PlatformAccountChangeSupport.ReadAsync(fixture, second.AccountId).ConfigureAwait(true);

            Assert.Equal(1, new[] { a, b }.Count(account => account.Status == AccountStatus.Active));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task TwoAdministratorsRevokingEachOtherAtOnceLeaveExactlyOneAdministrator()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "first-admin@example.test", name: "Ana First").ConfigureAwait(true);
        using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "second-admin@example.test", name: "Sara Second").ConfigureAwait(true);
        string firstVersion = PlatformAccountChangeSupport.IfMatch(await PlatformAccountChangeSupport.ReadAsync(fixture, first.AccountId).ConfigureAwait(true));
        string secondVersion = PlatformAccountChangeSupport.IfMatch(await PlatformAccountChangeSupport.ReadAsync(fixture, second.AccountId).ConfigureAwait(true));
        Guid firstGrant = await GrantFlow.SeedGrantedAsync(fixture, first.AccountId, SensitiveOperations.PlatformAdministratorRevoke, second.AccountId.ToString("D")).ConfigureAwait(true);
        Guid secondGrant = await GrantFlow.SeedGrantedAsync(fixture, second.AccountId, SensitiveOperations.PlatformAdministratorRevoke, first.AccountId.ToString("D")).ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(
            PlatformAccountChangeSupport.RevokeAdministratorAsync(first.Session, second.AccountId, secondVersion, firstGrant),
            PlatformAccountChangeSupport.RevokeAdministratorAsync(second.Session, first.AccountId, firstVersion, secondGrant)).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Forbidden));
            bool a = await PlatformAccountChangeSupport.IsAdministratorAsync(fixture, first.AccountId).ConfigureAwait(true);
            bool b = await PlatformAccountChangeSupport.IsAdministratorAsync(fixture, second.AccountId).ConfigureAwait(true);

            Assert.NotEqual(a, b);
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task TheSameGrantUsedTwiceAtOnceChangesTheAccountOnce()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount actor = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "actor-admin@example.test").ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "tiago@example.test", "Tiago Target").ConfigureAwait(true);
        string version = PlatformAccountChangeSupport.IfMatch(await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true));
        Guid grant = await GrantFlow.SeedGrantedAsync(fixture, actor.AccountId, SensitiveOperations.PlatformAdministratorGrant, target.ToString("D")).ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(
            PlatformAccountChangeSupport.GrantAdministratorAsync(actor.Session, target, version, grant),
            PlatformAccountChangeSupport.GrantAdministratorAsync(actor.Session, target, version, grant)).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.PreconditionFailed));
            _ = Assert.Single(await PlatformAccountChangeSupport.AuditAsync(fixture, Core.Features.Audit.AuditActions.PlatformAdministratorGranted).ConfigureAwait(true));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }
}