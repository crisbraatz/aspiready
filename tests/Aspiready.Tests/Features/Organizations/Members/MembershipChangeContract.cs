using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members;

internal static class MembershipChangeContract
{
    public static async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public static async Task ForbiddenForMemberAsync(MembershipChangeCall send, MembershipStatus targetStatus)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount plain = await scenario.SignInAsync("plain@example.test").ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("target@example.test", "Tiago Target", status: targetStatus).ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        using HttpResponseMessage response = await send(plain.Session, scenario, target, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, scenario, target, before).ConfigureAwait(true);
    }

    public static async Task OrganizationNotFoundForOutsiderAndBlockedAdministratorAsync(MembershipChangeCall send, MembershipStatus targetStatus)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
        using SeededAccount blocked = await scenario.SignInAsync("blocked@example.test", MembershipRole.Administrator, MembershipStatus.Blocked).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("target@example.test", "Tiago Target", status: targetStatus).ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        foreach (SeededAccount caller in new[] { outsider, blocked })
        {
            using HttpResponseMessage response = await send(caller.Session, scenario, target, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        }

        await AssertUnchangedAsync(fixture, scenario, target, before).ConfigureAwait(true);
    }

    public static async Task OrganizationNotFoundWhenNotActiveAsync(MembershipChangeCall send, MembershipStatus targetStatus, OrganizationStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: status).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("target@example.test", "Tiago Target", status: targetStatus).ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        using HttpResponseMessage response = await send(scenario.Administrator.Session, scenario, target, MembershipChangeSupport.IfMatch(before)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, scenario, target, before).ConfigureAwait(true);
    }

    public static async Task VersionMismatchAsync(MembershipChangeCall send, MembershipStatus targetStatus, string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("target@example.test", "Tiago Target", status: targetStatus).ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        using HttpResponseMessage response = await send(scenario.Administrator.Session, scenario, target, ifMatch).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "membership.versionMismatch").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, scenario, target, before).ConfigureAwait(true);
    }

    public static async Task SelfAsync(MembershipChangeCall send)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Membership own = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, scenario.Administrator.AccountId).ConfigureAwait(true);

        using HttpResponseMessage response = await send(scenario.Administrator.Session, scenario, scenario.Administrator.AccountId, MembershipChangeSupport.IfMatch(own)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "membership.self").ConfigureAwait(true);
        await AssertUnchangedAsync(fixture, scenario, scenario.Administrator.AccountId, own).ConfigureAwait(true);
    }

    public static async Task MemberNotFoundAsync(MembershipChangeCall send, MembershipStatus targetStatus)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        Guid removed = await scenario.AddMemberAsync("removed@example.test", "Rui Removed", status: MembershipStatus.Removed).ConfigureAwait(true);
        SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "owner2@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        Guid foreign = await OrganizationMembershipSeed.AddMemberAsync(fixture, scenario.Api, "foreign@example.test", "Fabio Foreign", other.Organization.Id, status: targetStatus).ConfigureAwait(true);

        foreach (Guid target in new[] { Guid.NewGuid(), removed, foreign })
        {
            using HttpResponseMessage response = await send(scenario.Administrator.Session, scenario, target, "1").ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "membership.notFound").ConfigureAwait(true);
        }
    }

    public static async Task AssertUnchangedAsync(IntegrationFixture fixture, MemberScenario scenario, Guid target, Membership before)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(scenario);
        ArgumentNullException.ThrowIfNull(before);

        Membership after = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(false);

        Assert.Equal(before.Role, after.Role);
        Assert.Equal(before.Status, after.Status);
        Assert.Equal(before.Version, after.Version);
        Assert.Empty(fixture.Emails.Delivered);
    }
}