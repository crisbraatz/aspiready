using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members.RemoveMember;

[Trait("Category", "Integration")]
public sealed class RemoveMemberTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await MembershipChangeContract.InitializeAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData(MembershipStatus.Active)]
    [InlineData(MembershipStatus.Blocked)]
    public async Task RemovingAnActiveOrBlockedMemberRemovesAuditsAndNotifies(MembershipStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount target = await scenario.SignInAsync("tiago@example.test", status: status, name: "Tiago Target").ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await Call(scenario.Administrator.Session, scenario, target.AccountId, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);
        using HttpResponseMessage detail = await Get(scenario.Administrator.Session, scenario, target.AccountId).ConfigureAwait(true);
        using HttpResponseMessage access = await target.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Membership after = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target.AccountId).ConfigureAwait(true);
        Assert.Equal(MembershipStatus.Removed, after.Status);
        Assert.Equal(fixture.Time.GetStorableUtcNow(), after.RemovedAt);
        Assert.Equal(before.CreatedAt, after.CreatedAt);
        using JsonDocument gone = await ProblemAssert.HoldsAsync(detail, HttpStatusCode.NotFound, "membership.notFound").ConfigureAwait(true);
        using JsonDocument blockedOut = await ProblemAssert.HoldsAsync(access, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        AuditEntry entry = Assert.Single(await MembershipChangeSupport.AuditAsync(fixture, AuditActions.MembershipRemoved).ConfigureAwait(true));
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
    public async Task RemovingAnAlreadyRemovedMemberIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("tiago@example.test", "Tiago Target").ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);
        using HttpResponseMessage first = await Call(scenario.Administrator.Session, scenario, target, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

        using HttpResponseMessage second = await Call(scenario.Administrator.Session, scenario, target, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.NotFound, "membership.notFound").ConfigureAwait(true);
    }

    private static async Task<HttpResponseMessage> Get(ApiSession session, MemberScenario scenario, Guid target)
    {
        return await session.GetAsync($"{scenario.MembersPath}/{target}").ConfigureAwait(false);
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
    public async Task ChangingYourOwnMembershipAnswers409()
    {
        await MembershipChangeContract.SelfAsync(Call).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnUnknownRemovedOrForeignMemberIsNotFound()
    {
        await MembershipChangeContract.MemberNotFoundAsync(Call, MembershipStatus.Active).ConfigureAwait(true);
    }

    private static async Task<HttpResponseMessage> Call(ApiSession session, MemberScenario scenario, Guid target, string? ifMatch)
    {
        return await session.RequestAsync(HttpMethod.Delete, $"{scenario.MembersPath}/{target}", body: null, ifMatch: ifMatch).ConfigureAwait(false);
    }
}