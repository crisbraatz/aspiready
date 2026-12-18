using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Organizations.ReactivateOrganization;

[Trait("Category", "Integration")]
public sealed class ReactivateOrganizationTests : IAsyncLifetime
{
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
    public async Task ReactivatingChangesTheStatusAuditsAndNotifiesOnlyActiveAdministratorsOfActiveAccounts()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("second@example.test", "Sara Second", MembershipRole.Administrator).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("blocked-membership@example.test", "Bia Blocked", MembershipRole.Administrator, MembershipStatus.Blocked).ConfigureAwait(true);
        Guid blockedAccount = await scenario.AddMemberAsync("blocked-account@example.test", "Beto Account", MembershipRole.Administrator).ConfigureAwait(true);
        await PlatformAccountSeed.SetStatusAsync(fixture, blockedAccount, AccountStatus.Blocked).ConfigureAwait(true);
        _ = await scenario.AddMemberAsync("plain@example.test", "Paulo Plain").ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test", name: "Zed Platform").ConfigureAwait(true);
        Organization organization = await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        using HttpResponseMessage response = await OrganizationStatusSupport.ReactivateAsync(platform.Session, scenario.OrganizationId, OrganizationStatusSupport.IfMatch(organization)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual("suspended", body.RootElement.GetProperty("status").GetString(), StringComparer.Ordinal);
        Organization changed = await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
        Assert.Equal(OrganizationStatus.Active, changed.Status);
        Assert.Equal(changed.Version, body.RootElement.GetProperty("version").GetUInt32());
        Assert.NotEqual(organization.Version, changed.Version);
        AuditEntry entry = Assert.Single(await OrganizationStatusSupport.AuditAsync(fixture, AuditActions.OrganizationReactivated).ConfigureAwait(true));
        Assert.Equal(platform.AccountId, entry.ActorAccountId);
        Assert.Equal(scenario.OrganizationId, entry.OrganizationId);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 2, "both notices are delivered").ConfigureAwait(true);
        Assert.Equal(["administrator@example.test", "second@example.test"], fixture.Emails.Delivered.Select(email => email.RecipientAddress).Order(StringComparer.Ordinal), StringComparer.Ordinal);
        Assert.All(fixture.Emails.Delivered, email => Assert.Equal($"Your organization on {ProductIdentity.Current.Display} was reactivated", email.Subject));
        Assert.All(fixture.Emails.Delivered, email => Assert.DoesNotContain("Zed Platform", email.TextBody, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("1")]
    public async Task AMissingMalformedOrStaleVersionAnswers412AndChangesNothing(string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);
        Organization before = await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        using HttpResponseMessage response = await OrganizationStatusSupport.ReactivateAsync(platform.Session, scenario.OrganizationId, ifMatch).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "organization.versionMismatch").ConfigureAwait(true);
        Assert.Equal(before.Status, (await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).Status);
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task ACurrentVersionWithTheWrongStatusAnswers409()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);
        Organization before = await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        using HttpResponseMessage response = await OrganizationStatusSupport.ReactivateAsync(platform.Session, scenario.OrganizationId, OrganizationStatusSupport.IfMatch(before)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "organization.notSuspended").ConfigureAwait(true);
        Assert.Equal(OrganizationStatus.Active, (await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).Status);
    }

    [Fact]
    public async Task ANonAdministratorIsForbiddenEvenAsTheOrganizationAdministrator()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        Organization before = await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        using HttpResponseMessage response = await OrganizationStatusSupport.ReactivateAsync(scenario.Administrator.Session, scenario.OrganizationId, OrganizationStatusSupport.IfMatch(before)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        Assert.Equal(before.Status, (await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).Status);
    }

    [Fact]
    public async Task ABlockedPlatformAdministratorIsUnauthenticated()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);
        Organization before = await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
        await PlatformAccountSeed.SetStatusAsync(fixture, platform.AccountId, AccountStatus.Blocked).ConfigureAwait(true);

        using HttpResponseMessage response = await OrganizationStatusSupport.ReactivateAsync(platform.Session, scenario.OrganizationId, OrganizationStatusSupport.IfMatch(before)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnUnknownOrganizationIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "platform-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await OrganizationStatusSupport.ReactivateAsync(platform.Session, Guid.CreateVersion7(), "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task TheAntiforgeryTokenIsRequired()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);
        Organization before = await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        using HttpResponseMessage response = await OrganizationStatusSupport.ReactivateAsync(platform.Session, scenario.OrganizationId, OrganizationStatusSupport.IfMatch(before), withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(before.Status, (await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).Status);
    }
}