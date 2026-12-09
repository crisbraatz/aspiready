using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members.ChangeMemberRole;

[Trait("Category", "Integration")]
public sealed class ChangeMemberRoleTests : IAsyncLifetime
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
    public async Task PromotingAMemberUpdatesTheRoleAuditsItAndNotifiesThePerson()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("tiago@example.test", "Tiago Target").ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        using HttpResponseMessage response = await Send(scenario.Administrator.Session, scenario, target, "administrator", MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("administrator", body.RootElement.GetProperty("role").GetString());
        Assert.Equal("active", body.RootElement.GetProperty("status").GetString());
        Assert.Equal(target, body.RootElement.GetProperty("accountId").GetGuid());
        Membership after = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);
        Assert.Equal(MembershipRole.Administrator, after.Role);
        Assert.NotEqual(before.Version, after.Version);
        Assert.Equal(after.Version, body.RootElement.GetProperty("version").GetUInt32());
        AuditEntry entry = Assert.Single(await MembershipChangeSupport.AuditAsync(fixture, AuditActions.MembershipRoleChanged).ConfigureAwait(true));
        Assert.Equal(scenario.Administrator.AccountId, entry.ActorAccountId);
        Assert.Equal(target, entry.SubjectId);
        Assert.Equal(scenario.OrganizationId, entry.OrganizationId);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);
        EmailContent email = fixture.Emails.Delivered[0];
        Assert.Equal("tiago@example.test", email.RecipientAddress);
        Assert.Contains("Acme", email.TextBody, StringComparison.Ordinal);
        Assert.Contains("administrator", email.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Ana Administrator", email.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("administrator@example.test", email.TextBody, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task DemotingAnotherAdministratorWorksAndTakesEffectOnTheirNextRequest()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount second = await scenario.SignInAsync("second@example.test", MembershipRole.Administrator).ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, second.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await Send(scenario.Administrator.Session, scenario, second.AccountId, "member", MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);
        Membership secondOwn = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, scenario.Administrator.AccountId).ConfigureAwait(true);
        using HttpResponseMessage nextRequest = await Send(second.Session, scenario, scenario.Administrator.AccountId, "member", MembershipChangeSupport.IfMatch(secondOwn)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(nextRequest, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
    }

    [Fact]
    public async Task ABlockedMemberKeepsTheBlockWhenTheRoleChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("tiago@example.test", "Tiago Target", status: MembershipStatus.Blocked).ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        using HttpResponseMessage response = await Send(scenario.Administrator.Session, scenario, target, "administrator", MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Membership after = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);
        Assert.Equal(MembershipStatus.Blocked, after.Status);
        Assert.Equal(MembershipRole.Administrator, after.Role);
    }

    [Fact]
    public async Task TheSameRoleSucceedsWithoutAuditOrNotification()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("tiago@example.test", "Tiago Target").ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        using HttpResponseMessage response = await Send(scenario.Administrator.Session, scenario, target, "member", MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await MembershipChangeSupport.AuditAsync(fixture, AuditActions.MembershipRoleChanged).ConfigureAwait(true));
        await MembershipChangeContract.AssertUnchangedAsync(fixture, scenario, target, before).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("owner")]
    [InlineData("Administrator")]
    public async Task AnInvalidRoleAnswers400WithTheFieldCode(string? role)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("tiago@example.test", "Tiago Target").ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        using HttpResponseMessage response = await Send(scenario.Administrator.Session, scenario, target, role, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.role.invalid").ConfigureAwait(true);
        Assert.Equal("invitation.role.invalid", problem.RootElement.GetProperty("errors").GetProperty("role")[0].GetString());
        await MembershipChangeContract.AssertUnchangedAsync(fixture, scenario, target, before).ConfigureAwait(true);
    }

    [Fact]
    public async Task AMemberWhoIsNotAdministratorIsForbidden()
    {
        await MembershipChangeContract.ForbiddenForMemberAsync(Call, MembershipStatus.Active).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnOutsiderAndABlockedAdministratorGetOrganizationNotFound()
    {
        await MembershipChangeContract.OrganizationNotFoundForOutsiderAndBlockedAdministratorAsync(Call, MembershipStatus.Active).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(OrganizationStatus.Suspended)]
    [InlineData(OrganizationStatus.NeedsConfiguration)]
    public async Task AnOrganizationThatIsNotActiveIsNotFound(OrganizationStatus status)
    {
        await MembershipChangeContract.OrganizationNotFoundWhenNotActiveAsync(Call, MembershipStatus.Active, status).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-number")]
    [InlineData("1")]
    public async Task AMissingMalformedOrStaleVersionAnswers412(string? ifMatch)
    {
        await MembershipChangeContract.VersionMismatchAsync(Call, MembershipStatus.Active, ifMatch).ConfigureAwait(true);
    }

    [Fact]
    public async Task ChangingYourOwnRoleAnswers409()
    {
        await MembershipChangeContract.SelfAsync(Call).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnUnknownRemovedOrForeignMemberIsNotFound()
    {
        await MembershipChangeContract.MemberNotFoundAsync(Call, MembershipStatus.Active).ConfigureAwait(true);
    }

    private static Task<HttpResponseMessage> Call(ApiSession session, MemberScenario scenario, Guid target, string? ifMatch)
    {
        return Send(session, scenario, target, "member", ifMatch);
    }

    private static async Task<HttpResponseMessage> Send(ApiSession session, MemberScenario scenario, Guid target, string? role, string? ifMatch)
    {
        return await session.RequestAsync(HttpMethod.Put, $"{scenario.MembersPath}/{target}/role", new { role }, ifMatch: ifMatch).ConfigureAwait(false);
    }
}