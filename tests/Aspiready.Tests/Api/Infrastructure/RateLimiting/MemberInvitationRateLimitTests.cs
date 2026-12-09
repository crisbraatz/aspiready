using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class MemberInvitationRateLimitTests : IAsyncLifetime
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

        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.InvitationEmailQueue).ConfigureAwait(false);
    }

    [Fact]
    public async Task InvitingIsLimitedPerAccountWithRetryAfterAndAnotherAccountKeepsItsOwnBudget()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limits(accountPermits: 2, organizationPermits: 1000));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount second = await scenario.SignInAsync("second-administrator@example.test", MembershipRole.Administrator).ConfigureAwait(true);

            using HttpResponseMessage one = await Invite(scenario.Administrator, scenario, "one@example.test").ConfigureAwait(true);
            using HttpResponseMessage two = await Invite(scenario.Administrator, scenario, "two@example.test").ConfigureAwait(true);
            using HttpResponseMessage three = await Invite(scenario.Administrator, scenario, "three@example.test").ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await Invite(second, scenario, "four@example.test").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, one.StatusCode);
            Assert.Equal(HttpStatusCode.Created, two.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(three, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(three.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.Created, otherAccount.StatusCode);
            Assert.Equal(3, (await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).Length);
        }
    }

    [Fact]
    public async Task ResendAndChangeShareTheAccountBudgetButCancelAndListAreNotLimited()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limits(accountPermits: 2, organizationPermits: 1000));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            SeededInvitation first = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "first@example.test").ConfigureAwait(true);
            SeededInvitation second = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "second@example.test").ConfigureAwait(true);

            using HttpResponseMessage resend = await scenario.Administrator.Session.PostAsync($"{scenario.InvitationsPath}/{first.Invitation.Id}/resend", body: null).ConfigureAwait(true);
            using HttpResponseMessage change = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.InvitationsPath}/{second.Invitation.Id}", new { email = "changed@example.test" }).ConfigureAwait(true);
            using HttpResponseMessage limited = await scenario.Administrator.Session.PostAsync($"{scenario.InvitationsPath}/{first.Invitation.Id}/resend", body: null).ConfigureAwait(true);
            using HttpResponseMessage list = await scenario.Administrator.Session.GetAsync(scenario.InvitationsPath).ConfigureAwait(true);
            using HttpResponseMessage cancel = await scenario.Administrator.Session.RequestAsync(HttpMethod.Delete, $"{scenario.InvitationsPath}/{first.Invitation.Id}").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, resend.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            Assert.NotEqual(HttpStatusCode.TooManyRequests, cancel.StatusCode);
        }
    }

    [Fact]
    public async Task SendingIsAlsoLimitedPerOrganizationSoSeveralAdministratorsShareOneBudget()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limits(accountPermits: 1000, organizationPermits: 2));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount second = await scenario.SignInAsync("second-administrator@example.test", MembershipRole.Administrator).ConfigureAwait(true);
            SeededOrganization other = await OrganizationSeed.SeedAsync(fixture, "Other", "other@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
            using SeededAccount foreign = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "foreign-administrator@example.test", other.Organization.Id).ConfigureAwait(true);

            using HttpResponseMessage one = await Invite(scenario.Administrator, scenario, "one@example.test").ConfigureAwait(true);
            using HttpResponseMessage two = await Invite(second, scenario, "two@example.test").ConfigureAwait(true);
            using HttpResponseMessage three = await Invite(scenario.Administrator, scenario, "three@example.test").ConfigureAwait(true);
            using HttpResponseMessage otherOrganization = await foreign.Session.PostAsync($"/api/organizations/{other.Organization.Id}/invitations", new { email = "five@example.test", role = "member", language = "en" }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, one.StatusCode);
            Assert.Equal(HttpStatusCode.Created, two.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(three, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(three.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.Created, otherOrganization.StatusCode);
        }
    }

    [Fact]
    public async Task AnOutsiderAMemberAndABlockedAdministratorNeverConsumeTheOrganizationBudget()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limits(accountPermits: 1000, organizationPermits: 2));
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
            using SeededAccount member = await scenario.SignInAsync("member@example.test").ConfigureAwait(true);
            using SeededAccount blocked = await scenario.SignInAsync("blocked@example.test", MembershipRole.Administrator, MembershipStatus.Blocked).ConfigureAwait(true);

            for (int attempt = 0; attempt < 5; attempt++)
            {
                using HttpResponseMessage asOutsider = await Invite(outsider, scenario, $"a{attempt}@example.test").ConfigureAwait(true);
                using HttpResponseMessage asMember = await Invite(member, scenario, $"b{attempt}@example.test").ConfigureAwait(true);
                using HttpResponseMessage asBlocked = await Invite(blocked, scenario, $"c{attempt}@example.test").ConfigureAwait(true);

                Assert.Equal(HttpStatusCode.NotFound, asOutsider.StatusCode);
                Assert.Equal(HttpStatusCode.Forbidden, asMember.StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, asBlocked.StatusCode);
            }

            using HttpResponseMessage one = await Invite(scenario.Administrator, scenario, "one@example.test").ConfigureAwait(true);
            using HttpResponseMessage two = await Invite(scenario.Administrator, scenario, "two@example.test").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, one.StatusCode);
            Assert.Equal(HttpStatusCode.Created, two.StatusCode);
        }
    }

    [Fact]
    public async Task UnreachableValkeyAnswers503AndStoresNoInvitation()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);

            using HttpResponseMessage response = await Invite(scenario.Administrator, scenario, "one@example.test").ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
            Assert.Empty(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        }
    }

    private static Dictionary<string, string?> Limits(int accountPermits, int organizationPermits)
    {
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:OrganizationInvitations:PermitLimit"] = accountPermits.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RateLimiting:OrganizationInvitations:Window"] = "00:00:30",
            ["RateLimiting:OrganizationInvitationSending:PermitLimit"] = organizationPermits.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["RateLimiting:OrganizationInvitationSending:Window"] = "00:00:30",
        };
    }

    private static async Task<HttpResponseMessage> Invite(SeededAccount account, MemberScenario scenario, string email)
    {
        return await account.Session.PostAsync(scenario.InvitationsPath, new { email, role = "member", language = "en" }).ConfigureAwait(false);
    }
}