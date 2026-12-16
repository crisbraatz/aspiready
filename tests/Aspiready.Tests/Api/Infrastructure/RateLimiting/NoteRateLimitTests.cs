using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class NoteRateLimitTests : IAsyncLifetime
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

        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.NoteNotificationEmailQueue).ConfigureAwait(false);
    }

    [Fact]
    public async Task NoteChangesAreLimitedPerAccountWithRetryAfterButReadingIsNot()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(StringComparer.Ordinal)
        {
            ["RateLimiting:NoteChanges:PermitLimit"] = "2",
            ["RateLimiting:NoteChanges:Window"] = "00:00:30",
        };
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api, provisioned: true).ConfigureAwait(true);
            using SeededAccount second = await scenario.SignInAsync("second@example.test", MembershipRole.Administrator).ConfigureAwait(true);

            using HttpResponseMessage one = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "One", string.Empty).ConfigureAwait(true);
            using HttpResponseMessage two = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Two", string.Empty).ConfigureAwait(true);
            using HttpResponseMessage three = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Three", string.Empty).ConfigureAwait(true);
            using HttpResponseMessage read = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId).ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await NoteScenario.CreateAsync(second.Session, scenario.OrganizationId, "Four", string.Empty).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, one.StatusCode);
            Assert.Equal(HttpStatusCode.Created, two.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(three, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(three.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Equal(HttpStatusCode.Created, otherAccount.StatusCode);
            Assert.Equal(3, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task UnreachableValkeyAnswers503AndWritesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, api, provisioned: true).ConfigureAwait(true);

            using HttpResponseMessage response = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Blocked", string.Empty).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
            await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
        }
    }
}