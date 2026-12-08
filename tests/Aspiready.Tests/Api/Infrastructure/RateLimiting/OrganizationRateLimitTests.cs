using System.Net;

using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class OrganizationRateLimitTests : IAsyncLifetime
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

        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.OrganizationProvisioningQueue).ConfigureAwait(false);
    }

    [Fact]
    public async Task CreationIsLimitedPerAccountWithRetryAfter()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Organizations:AllowMultiple"] = "true",
            ["RateLimiting:OrganizationCreation:PermitLimit"] = "2",
            ["RateLimiting:OrganizationCreation:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "limited-one@example.test").ConfigureAwait(true);
            using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "limited-two@example.test").ConfigureAwait(true);

            using HttpResponseMessage one = await first.Session.PostAsync("/api/platform/organizations", Body("One")).ConfigureAwait(true);
            using HttpResponseMessage two = await first.Session.PostAsync("/api/platform/organizations", Body("Two")).ConfigureAwait(true);
            using HttpResponseMessage three = await first.Session.PostAsync("/api/platform/organizations", Body("Three")).ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await second.Session.PostAsync("/api/platform/organizations", Body("Four")).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Created, one.StatusCode);
            Assert.Equal(HttpStatusCode.Created, two.StatusCode);
            using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(three, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(three.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.Created, otherAccount.StatusCode);
        }
    }

    [Fact]
    public async Task InvitationManagementIsLimitedPerAccountAcrossResendAndChangeButNotCancel()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Limited Co", "limited@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:OrganizationInvitations:PermitLimit"] = "2",
            ["RateLimiting:OrganizationInvitations:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "invitations-one@example.test").ConfigureAwait(true);
            using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "invitations-two@example.test").ConfigureAwait(true);
            string path = $"/api/platform/organizations/{seeded.Organization.Id}/invitation";
            fixture.Time.Advance(TimeSpan.FromMinutes(1));

            using HttpResponseMessage resend = await first.Session.PostAsync($"{path}/resend", body: null).ConfigureAwait(true);
            await OrganizationSeed.WaitUntilSentAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);
            using HttpResponseMessage change = await first.Session.RequestAsync(HttpMethod.Put, path, new { email = "changed@example.test", language = "en" }).ConfigureAwait(true);
            await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 2, "both invitation e-mails are delivered").ConfigureAwait(true);
            await OrganizationSeed.WaitUntilSentAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);
            using HttpResponseMessage limited = await first.Session.PostAsync($"{path}/resend", body: null).ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await second.Session.PostAsync($"{path}/resend", body: null).ConfigureAwait(true);
            await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 3, "the third invitation e-mail is delivered").ConfigureAwait(true);
            await OrganizationSeed.WaitUntilSentAsync(fixture, seeded.Organization.Id).ConfigureAwait(true);
            using HttpResponseMessage cancel = await first.Session.RequestAsync(HttpMethod.Delete, path).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, resend.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, change.StatusCode);
            using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limited.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.NoContent, otherAccount.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, cancel.StatusCode);
        }
    }

    private static object Body(string name)
    {
        return new { name, responsibleEmail = "owner@example.test", language = "en" };
    }
}