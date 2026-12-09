using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members.UnblockMember;

[Trait("Category", "Integration")]
public sealed class UnblockMemberTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await MembershipChangeContract.InitializeAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task UnblockingRestoresAccessAuditsAndNotifies()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount target = await scenario.SignInAsync("tiago@example.test", status: MembershipStatus.Blocked, name: "Tiago Target").ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await Call(scenario.Administrator.Session, scenario, target.AccountId, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        using HttpResponseMessage access = await target.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("active", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(HttpStatusCode.OK, access.StatusCode);
        Membership after = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target.AccountId).ConfigureAwait(true);
        Assert.Equal(MembershipStatus.Active, after.Status);
        Assert.Null(after.BlockedAt);
        AuditEntry entry = Assert.Single(await MembershipChangeSupport.AuditAsync(fixture, AuditActions.MembershipUnblocked).ConfigureAwait(true));
        Assert.Equal(scenario.Administrator.AccountId, entry.ActorAccountId);
        Assert.Equal(target.AccountId, entry.SubjectId);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);
        EmailContent email = fixture.Emails.Delivered[0];
        Assert.Equal("tiago@example.test", email.RecipientAddress);
        Assert.Contains("Acme", email.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Ana Administrator", email.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("administrator@example.test", email.TextBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnblockingAnActiveMemberAnswers412()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("tiago@example.test", "Tiago Target").ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        using HttpResponseMessage response = await Call(scenario.Administrator.Session, scenario, target, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "membership.versionMismatch").ConfigureAwait(true);
    }

    [Fact]
    public async Task AMemberWhoIsNotAdministratorIsForbidden()
    {
        await MembershipChangeContract.ForbiddenForMemberAsync(Call, MembershipStatus.Blocked).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnOutsiderAndABlockedAdministratorGetOrganizationNotFound()
    {
        await MembershipChangeContract.OrganizationNotFoundForOutsiderAndBlockedAdministratorAsync(Call, MembershipStatus.Blocked).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(OrganizationStatus.Suspended)]
    [InlineData(OrganizationStatus.NeedsConfiguration)]
    public async Task AnOrganizationThatIsNotActiveIsNotFound(OrganizationStatus status)
    {
        await MembershipChangeContract.OrganizationNotFoundWhenNotActiveAsync(Call, MembershipStatus.Blocked, status).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-number")]
    [InlineData("1")]
    public async Task AMissingMalformedOrStaleVersionAnswers412(string? ifMatch)
    {
        await MembershipChangeContract.VersionMismatchAsync(Call, MembershipStatus.Blocked, ifMatch).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnUnknownRemovedOrForeignMemberIsNotFound()
    {
        await MembershipChangeContract.MemberNotFoundAsync(Call, MembershipStatus.Blocked).ConfigureAwait(true);
    }

    private static async Task<HttpResponseMessage> Call(ApiSession session, MemberScenario scenario, Guid target, string? ifMatch)
    {
        return await session.RequestAsync(HttpMethod.Delete, $"{scenario.MembersPath}/{target}/block", body: null, ifMatch: ifMatch).ConfigureAwait(false);
    }
}