using System.Globalization;
using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class GeneralOrganizationRateLimitTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task MembersShareTheOrganizationBudget()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(OrganizationLimit(3));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount member = await scenario.SignInAsync("member@example.test").ConfigureAwait(true);

            await AssertAllowedAsync(scenario.Administrator, scenario.MembersPath, 2).ConfigureAwait(true);
            await AssertAllowedAsync(member, scenario.MembersPath, 1).ConfigureAwait(true);

            using HttpResponseMessage administratorRejected = await scenario.Administrator.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);
            using HttpResponseMessage memberRejected = await member.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);

            using JsonDocument administratorProblem = await ProblemAssert.HoldsAsync(administratorRejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            using JsonDocument memberProblem = await ProblemAssert.HoldsAsync(memberRejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            Assert.True(administratorRejected.Headers.Contains("Retry-After"));
        }
    }

    [Fact]
    public async Task AnotherOrganizationIsUnaffected()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(OrganizationLimit(2));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "other-owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
            using SeededAccount otherAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "other-administrator@example.test", other.Organization.Id).ConfigureAwait(true);
            string otherPath = $"/api/organizations/{other.Organization.Id}/members";

            await AssertAllowedAsync(scenario.Administrator, scenario.MembersPath, 2).ConfigureAwait(true);
            using HttpResponseMessage rejected = await scenario.Administrator.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);
            await AssertAllowedAsync(otherAdministrator, otherPath, 2).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task OutsidersNeitherSpendNorSeeTheOrganizationBudget()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(OrganizationLimit(2));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);

            await AssertStatusAsync(outsider, scenario.MembersPath, HttpStatusCode.NotFound, 4).ConfigureAwait(true);
            await AssertAllowedAsync(scenario.Administrator, scenario.MembersPath, 2).ConfigureAwait(true);
            using HttpResponseMessage rejected = await scenario.Administrator.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);
            await AssertStatusAsync(outsider, scenario.MembersPath, HttpStatusCode.NotFound, 1).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task BlockedMembersAreNotCounted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(OrganizationLimit(2));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount blocked = await scenario.SignInAsync("blocked@example.test", status: MembershipStatus.Blocked).ConfigureAwait(true);

            await AssertStatusAsync(blocked, scenario.MembersPath, HttpStatusCode.NotFound, 4).ConfigureAwait(true);
            await AssertAllowedAsync(scenario.Administrator, scenario.MembersPath, 2).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task PlatformAdministratorsWithoutMembershipAreNotCounted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(OrganizationLimit(2));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount platformAdministrator = await scenario.SignInPlatformAdministratorAsync("platform@example.test").ConfigureAwait(true);

            for (int attempt = 0; attempt < 4; attempt++)
            {
                using HttpResponseMessage response = await platformAdministrator.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);
                Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
            }

            await AssertAllowedAsync(scenario.Administrator, scenario.MembersPath, 2).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task SuspendedOrganizationsAreNotCounted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(OrganizationLimit(2));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api, OrganizationStatus.Suspended).ConfigureAwait(true);

            for (int attempt = 0; attempt < 4; attempt++)
            {
                using HttpResponseMessage response = await scenario.Administrator.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);
                Assert.NotEqual(HttpStatusCode.TooManyRequests, response.StatusCode);
            }
        }
    }

    [Fact]
    public async Task PlatformOrganizationRoutesAreNotOrganizationRoutes()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(OrganizationLimit(2));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount platformAdministrator = await scenario.SignInPlatformAdministratorAsync("platform@example.test").ConfigureAwait(true);

            for (int attempt = 0; attempt < 4; attempt++)
            {
                using HttpResponseMessage platform = await platformAdministrator.Session.GetAsync($"/api/platform/organizations/{scenario.OrganizationId}").ConfigureAwait(true);
                using HttpResponseMessage listing = await scenario.Administrator.Session.GetAsync("/api/organizations").ConfigureAwait(true);

                Assert.Equal(HttpStatusCode.OK, platform.StatusCode);
                Assert.Equal(HttpStatusCode.OK, listing.StatusCode);
            }

            await AssertAllowedAsync(scenario.Administrator, scenario.MembersPath, 2).ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task RequestsRejectedEarlierDoNotResolveMembership()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = OrganizationLimit(100);
        settings["RateLimiting:General:Account"] = "2";
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);

            fixture.Logs.Clear();
            using HttpResponseMessage allowed = await scenario.Administrator.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);
            int allowedMembershipQueries = MembershipQueries(fixture);

            fixture.Logs.Clear();
            using HttpResponseMessage rejected = await scenario.Administrator.Session.GetAsync(scenario.MembersPath).ConfigureAwait(true);
            int rejectedMembershipQueries = MembershipQueries(fixture);

            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
            Assert.True(allowedMembershipQueries > 0);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(rejected, HttpStatusCode.TooManyRequests, "rateLimit.general").ConfigureAwait(true);
            Assert.Equal(0, rejectedMembershipQueries);
        }
    }

    private static Dictionary<string, string?> OrganizationLimit(int limit)
    {
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:General:Organization"] = limit.ToString(CultureInfo.InvariantCulture),
        };
    }

    private static int MembershipQueries(IntegrationFixture fixture)
    {
        return fixture.Logs.Messages.Count(message => message.Contains("Executed DbCommand", StringComparison.Ordinal) && message.Contains("memberships", StringComparison.OrdinalIgnoreCase));
    }

    private static async Task AssertAllowedAsync(SeededAccount account, string path, int count)
    {
        await AssertStatusAsync(account, path, HttpStatusCode.OK, count).ConfigureAwait(false);
    }

    private static async Task AssertStatusAsync(SeededAccount account, string path, HttpStatusCode status, int count)
    {
        for (int attempt = 0; attempt < count; attempt++)
        {
            using HttpResponseMessage response = await account.Session.GetAsync(path).ConfigureAwait(false);
            Assert.Equal(status, response.StatusCode);
        }
    }
}