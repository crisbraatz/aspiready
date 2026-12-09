using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Features.Platform.Accounts;
using Aspiready.Tests.Features.Platform.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Platform;

[Trait("Category", "Integration")]
public sealed class PlatformAdministrationPrivacyTests : IAsyncLifetime
{
    private const string TargetName = "Quillon Wexford";

    private const string TargetEmail = "quillon.wexford@example.test";

    private const string SearchTerm = "wexfordsearch";

    private const string OrganizationName = "Zephyrine Holdings";

    private const string ActorName = "Marlowe Actorson";

    private const string ActorEmail = "marlowe.actorson@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EveryPlatformActionLeavesNoNamesAddressesOrSearchTermsInLogsTracesOrAuditEntries()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
        using SeededAccount actor = await PlatformAdministratorSeed.SignedInAsync(fixture, api, ActorEmail, name: ActorName).ConfigureAwait(true);
        Guid target = await PlatformAccountSeed.AddAsync(fixture, api, TargetEmail, TargetName).ConfigureAwait(true);
        using TraceCapture traces = new();

        await ExercisePlatformAsync(fixture, actor, target, scenario.OrganizationId).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count >= 5, "the notifications are delivered").ConfigureAwait(true);
        Assert.DoesNotContain(fixture.Logs.Messages, ContainsPrivateText);
        Assert.Contains(traces.Values, value => string.Equals(value, "/api/platform/accounts", StringComparison.Ordinal));
        Assert.DoesNotContain(traces.Values, ContainsPrivateText);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            string serialized = JsonSerializer.Serialize(await platform.AuditEntries.AsNoTracking().ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

            Assert.True(serialized.Length > 2);
            Assert.False(ContainsPrivateText(serialized));
        }

        Assert.All(fixture.Emails.Delivered, email => Assert.DoesNotContain(ActorName, email.TextBody, StringComparison.OrdinalIgnoreCase));
        Assert.All(fixture.Emails.Delivered, email => Assert.DoesNotContain(ActorEmail, email.TextBody, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task ExercisePlatformAsync(IntegrationFixture fixture, SeededAccount actor, Guid target, Guid organizationId)
    {
        using HttpResponseMessage search = await actor.Session.GetAsync($"/api/platform/accounts?search={SearchTerm}&status=active").ConfigureAwait(false);
        using HttpResponseMessage searchByEmail = await actor.Session.GetAsync($"/api/platform/accounts?search={Uri.EscapeDataString(TargetEmail)}").ConfigureAwait(false);
        using HttpResponseMessage detail = await actor.Session.GetAsync($"/api/platform/accounts/{target}").ConfigureAwait(false);
        Assert.Equal(HttpStatusCode.OK, search.StatusCode);
        Assert.Equal(HttpStatusCode.OK, searchByEmail.StatusCode);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);

        await ChangeAccountAsync(fixture, target, version => PlatformAccountChangeSupport.BlockAsync(actor.Session, target, version)).ConfigureAwait(false);
        await ChangeAccountAsync(fixture, target, version => PlatformAccountChangeSupport.UnblockAsync(actor.Session, target, version)).ConfigureAwait(false);
        Guid grant = await GrantFlow.SeedGrantedAsync(fixture, actor.AccountId, SensitiveOperations.PlatformAdministratorGrant, target.ToString("D")).ConfigureAwait(false);
        await ChangeAccountAsync(fixture, target, version => PlatformAccountChangeSupport.GrantAdministratorAsync(actor.Session, target, version, grant)).ConfigureAwait(false);
        Guid revoke = await GrantFlow.SeedGrantedAsync(fixture, actor.AccountId, SensitiveOperations.PlatformAdministratorRevoke, target.ToString("D")).ConfigureAwait(false);
        await ChangeAccountAsync(fixture, target, version => PlatformAccountChangeSupport.RevokeAdministratorAsync(actor.Session, target, version, revoke)).ConfigureAwait(false);
        await ChangeOrganizationAsync(fixture, organizationId, version => OrganizationStatusSupport.SuspendAsync(actor.Session, organizationId, version)).ConfigureAwait(false);
        await ChangeOrganizationAsync(fixture, organizationId, version => OrganizationStatusSupport.ReactivateAsync(actor.Session, organizationId, version)).ConfigureAwait(false);
    }

    private static async Task ChangeAccountAsync(IntegrationFixture fixture, Guid accountId, Func<string, Task<HttpResponseMessage>> send)
    {
        string version = PlatformAccountChangeSupport.IfMatch(await PlatformAccountChangeSupport.ReadAsync(fixture, accountId).ConfigureAwait(false));
        using HttpResponseMessage response = await send(version).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task ChangeOrganizationAsync(IntegrationFixture fixture, Guid organizationId, Func<string, Task<HttpResponseMessage>> send)
    {
        string version = OrganizationStatusSupport.IfMatch(await OrganizationStatusSupport.ReadAsync(fixture, organizationId).ConfigureAwait(false));
        using HttpResponseMessage response = await send(version).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static bool ContainsPrivateText(string value)
    {
        return value.Contains(TargetName, StringComparison.OrdinalIgnoreCase)
            || value.Contains("wexford", StringComparison.OrdinalIgnoreCase)
            || value.Contains(TargetEmail, StringComparison.OrdinalIgnoreCase)
            || value.Contains(SearchTerm, StringComparison.OrdinalIgnoreCase)
            || value.Contains(ActorName, StringComparison.OrdinalIgnoreCase)
            || value.Contains(ActorEmail, StringComparison.OrdinalIgnoreCase)
            || value.Contains(OrganizationName, StringComparison.OrdinalIgnoreCase);
    }
}