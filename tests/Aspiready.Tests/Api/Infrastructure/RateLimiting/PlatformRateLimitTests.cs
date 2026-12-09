using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Tests.Features.Platform.Accounts;
using Aspiready.Tests.Features.Platform.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class PlatformRateLimitTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);

        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.AccountAdministrationNotificationEmailQueue).ConfigureAwait(false);
        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.OrganizationStatusNotificationEmailQueue).ConfigureAwait(false);
    }

    [Fact]
    public async Task EveryPlatformChangeChargesTheSameBudgetPerAccountAndReadingIsNotLimited()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(StringComparer.Ordinal)
        {
            ["RateLimiting:PlatformChanges:PermitLimit"] = "4",
            ["RateLimiting:PlatformChanges:Window"] = "00:00:30",
        };
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount actor = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api, "actor-admin@example.test").ConfigureAwait(true);
            using SeededAccount other = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api, "other-admin@example.test").ConfigureAwait(true);
            Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "target@example.test", "Tiago Target").ConfigureAwait(true);
            Guid grant = await GrantFlow.SeedGrantedAsync(fixture, actor.AccountId, SensitiveOperations.PlatformAdministratorGrant, target.ToString("D")).ConfigureAwait(true);
            string version = PlatformAccountChangeSupport.IfMatch(await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true));

            using HttpResponseMessage block = await PlatformAccountChangeSupport.BlockAsync(actor.Session, target, version).ConfigureAwait(true);
            using HttpResponseMessage unblock = await PlatformAccountChangeSupport.UnblockAsync(actor.Session, target, "2").ConfigureAwait(true);
            using HttpResponseMessage grantResponse = await PlatformAccountChangeSupport.GrantAdministratorAsync(actor.Session, target, "3", grant).ConfigureAwait(true);
            using HttpResponseMessage revoke = await PlatformAccountChangeSupport.RevokeAdministratorAsync(actor.Session, target, "3", Guid.CreateVersion7()).ConfigureAwait(true);
            using HttpResponseMessage suspend = await OrganizationStatusSupport.SuspendAsync(actor.Session, Guid.CreateVersion7(), "1").ConfigureAwait(true);
            using HttpResponseMessage read = await actor.Session.GetAsync("/api/platform/accounts").ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await PlatformAccountChangeSupport.UnblockAsync(other.Session, target, "1").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, block.StatusCode);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, unblock.StatusCode);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, grantResponse.StatusCode);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, revoke.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(suspend, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(suspend.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, otherAccount.StatusCode);
        }
    }

    [Fact]
    public async Task UnreachableValkeyAnswers503AndChangesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount actor = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api, "actor-admin@example.test").ConfigureAwait(true);
            Guid target = await PlatformAccountSeed.AddAsync(fixture, api, "target@example.test", "Tiago Target").ConfigureAwait(true);
            Account before = await PlatformAccountChangeSupport.ReadAsync(fixture, target).ConfigureAwait(true);

            using HttpResponseMessage response = await PlatformAccountChangeSupport.BlockAsync(actor.Session, target, PlatformAccountChangeSupport.IfMatch(before)).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
            await PlatformAccountChangeContract.AssertUnchangedAsync(fixture, target, before, targetIsAdministrator: false).ConfigureAwait(true);
            Assert.Empty(await PlatformAccountChangeSupport.AuditAsync(fixture, Core.Features.Audit.AuditActions.AccountBlocked).ConfigureAwait(true));
        }
    }
}