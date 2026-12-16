using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Notes;

[Trait("Category", "Integration")]
public sealed class NoteAccessTests : IAsyncLifetime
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
    public async Task EveryKindOfNonMemberGetsOrganizationNotFoundBeforeTheOrganizationDatabaseIsNeeded()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
        using SeededAccount removed = await scenario.SignInAsync("removed@example.test", status: MembershipStatus.Removed).ConfigureAwait(true);
        using SeededAccount blocked = await scenario.SignInAsync("blocked@example.test", MembershipRole.Administrator, MembershipStatus.Blocked).ConfigureAwait(true);
        using SeededAccount platformAdministrator = await scenario.SignInPlatformAdministratorAsync("platform@example.test").ConfigureAwait(true);

        foreach (SeededAccount caller in new[] { outsider, removed, blocked, platformAdministrator })
        {
            using HttpResponseMessage response = await NoteScenario.CreateAsync(caller.Session, scenario.OrganizationId, "Title", "Body").ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        }

        using HttpResponseMessage member = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Title", "Body").ConfigureAwait(true);

        using JsonDocument unavailable = await ProblemAssert.HoldsAsync(member, HttpStatusCode.ServiceUnavailable, "organization.unavailable").ConfigureAwait(true);
    }

    [Theory]
    [InlineData(OrganizationStatus.Suspended)]
    [InlineData(OrganizationStatus.NeedsConfiguration)]
    public async Task AnOrganizationThatIsNotActiveIsNotFoundForItsMembers(OrganizationStatus status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: status, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Title", "Body").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
    }

    [Theory]
    [InlineData("failure")]
    [InlineData("staleSchema")]
    public async Task AFailedOrStaleOrganizationAnswers503ForThatOrganizationOnly(string kind)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario healthy = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "owner2@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount otherAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, healthy.Api, "other-admin@example.test", other.Organization.Id).ConfigureAwait(true);
        string damage = string.Equals(kind, "failure", StringComparison.Ordinal) ? "\"LastFailure\" = 'migration failed'" : "\"SchemaVersion\" = 'old'";

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"DatabaseLocations\" SET {damage} WHERE \"OrganizationId\" = '{other.Organization.Id}'", cancellationToken).ConfigureAwait(true);

        using HttpResponseMessage broken = await NoteScenario.CreateAsync(otherAdministrator.Session, other.Organization.Id, "Title", "Body").ConfigureAwait(true);
        using HttpResponseMessage working = await NoteScenario.CreateAsync(healthy.Administrator.Session, healthy.OrganizationId, "Title", "Body").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(broken, HttpStatusCode.ServiceUnavailable, "organization.unavailable").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Created, working.StatusCode);
        await NoteScenario.AssertNothingWrittenAsync(fixture, other.Organization.Id).ConfigureAwait(true);
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, healthy.OrganizationId).ConfigureAwait(true));
    }
}