using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Tests.Features.Organizations.Members;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class MembershipRateLimitTests : IAsyncLifetime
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

        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.MembershipNotificationEmailQueue).ConfigureAwait(false);
    }

    [Fact]
    public async Task MembershipChangesAreLimitedPerAccountWithRetryAfterButReadingIsNot()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(StringComparer.Ordinal)
        {
            ["RateLimiting:MembershipChanges:PermitLimit"] = "2",
            ["RateLimiting:MembershipChanges:Window"] = "00:00:30",
        };
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            using SeededAccount second = await scenario.SignInAsync("second@example.test", MembershipRole.Administrator).ConfigureAwait(true);
            Guid target = await scenario.AddMemberAsync("target@example.test", "Tiago Target").ConfigureAwait(true);

            using HttpResponseMessage one = await ChangeRole(scenario.Administrator, scenario, target, "administrator").ConfigureAwait(true);
            using HttpResponseMessage two = await ChangeRole(scenario.Administrator, scenario, target, "member").ConfigureAwait(true);
            using HttpResponseMessage three = await ChangeRole(scenario.Administrator, scenario, target, "administrator").ConfigureAwait(true);
            using HttpResponseMessage read = await scenario.Administrator.Session.GetAsync($"{scenario.MembersPath}/{target}").ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await ChangeRole(second, scenario, target, "administrator").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, one.StatusCode);
            Assert.Equal(HttpStatusCode.OK, two.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(three, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(three.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Equal(HttpStatusCode.OK, otherAccount.StatusCode);
        }
    }

    [Fact]
    public async Task UnreachableValkeyAnswers503AndChangesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api).ConfigureAwait(true);
            Guid target = await scenario.AddMemberAsync("target@example.test", "Tiago Target").ConfigureAwait(true);

            using HttpResponseMessage response = await ChangeRole(scenario.Administrator, scenario, target, "administrator").ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
            Assert.Equal(MembershipRole.Member, (await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true)).Role);
        }
    }

    private static async Task<HttpResponseMessage> ChangeRole(SeededAccount account, MemberScenario scenario, Guid target, string role)
    {
        using HttpResponseMessage detail = await account.Session.GetAsync($"{scenario.MembersPath}/{target}").ConfigureAwait(false);
        using JsonDocument body = JsonDocument.Parse(await detail.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
        string version = body.RootElement.GetProperty("version").GetUInt32().ToString(System.Globalization.CultureInfo.InvariantCulture);

        return await account.Session.RequestAsync(HttpMethod.Put, $"{scenario.MembersPath}/{target}/role", new { role }, ifMatch: version).ConfigureAwait(false);
    }
}