using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class AccountRateLimitTests : IAsyncLifetime
{
    private const string ProfileAddress = "/api/account/profile";

    private const string NamePath = "/api/account/name";

    private const string PhotoPath = "/api/account/photo";

    private const string LanguagePath = "/api/account/language";

    private const string AppearancePath = "/api/account/appearance";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.EmailChangeEmailQueue).ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);

        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.EmailChangeEmailQueue).ConfigureAwait(false);
    }

    [Fact]
    public async Task NameLanguageAppearanceAndPhotoRemovalShareOneProfileChangesCounterPerAccountAndReadingIsNotCounted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limit("ProfileChanges", permitLimit: 3));
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "profile-shared@example.test", platformAdministrator: false).ConfigureAwait(true);
            using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "profile-other@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage name = await account.Session.RequestAsync(HttpMethod.Put, NamePath, new { name = "Counted Once" }, ifMatch: "1").ConfigureAwait(true);
            using HttpResponseMessage language = await account.Session.RequestAsync(HttpMethod.Put, LanguagePath, new { language = "pt-BR" }).ConfigureAwait(true);
            using HttpResponseMessage appearance = await account.Session.RequestAsync(HttpMethod.Put, AppearancePath, new { appearance = "Dark" }).ConfigureAwait(true);
            using HttpResponseMessage removal = await account.Session.RequestAsync(HttpMethod.Delete, PhotoPath, ifMatch: "4").ConfigureAwait(true);
            using HttpResponseMessage read = await account.Session.GetAsync(ProfileAddress).ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await other.Session.RequestAsync(HttpMethod.Put, AppearancePath, new { appearance = "Dark" }).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.NoContent, name.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, language.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, appearance.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(removal, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(removal.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            Assert.Equal(HttpStatusCode.NoContent, otherAccount.StatusCode);
        }
    }

    [Fact]
    public async Task PhotoUploadsHaveTheirOwnCounterSeparateFromProfileChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = Limit("PhotoUploads", permitLimit: 1);
        settings["RateLimiting:ProfileChanges:PermitLimit"] = "1";
        settings["RateLimiting:ProfileChanges:Window"] = "00:00:30";
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-separate@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage upload = await LogoRequests.UploadToAsync(account, PhotoPath, LogoRequests.Png(), "1").ConfigureAwait(true);
            using HttpResponseMessage uploadAgain = await LogoRequests.UploadToAsync(account, PhotoPath, LogoRequests.Png(), "2").ConfigureAwait(true);
            using HttpResponseMessage name = await account.Session.RequestAsync(HttpMethod.Put, NamePath, new { name = "Still Allowed" }, ifMatch: "2").ConfigureAwait(true);
            using HttpResponseMessage nameAgain = await account.Session.RequestAsync(HttpMethod.Put, NamePath, new { name = "Not Allowed" }, ifMatch: "3").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
            using JsonDocument uploadProblem = await ProblemAssert.HoldsAsync(uploadAgain, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(uploadAgain.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.NoContent, name.StatusCode);
            using JsonDocument nameProblem = await ProblemAssert.HoldsAsync(nameAgain, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task RequestingAndResendingACodeShareOneEmailChangeRequestsCounterPerAccount()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limit("EmailChangeRequests", permitLimit: 2));
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "request-shared@example.test", platformAdministrator: false).ConfigureAwait(true);
            using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "request-other@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage request = await EmailChangeFlow.RequestAsync(fixture, account, "shared-new@example.test").ConfigureAwait(true);
            fixture.Time.Advance(TimeSpan.FromMinutes(2));
            using HttpResponseMessage resend = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);
            using HttpResponseMessage limitedRequest = await EmailChangeFlow.RequestAsync(fixture, account, "shared-again@example.test").ConfigureAwait(true);
            fixture.Time.Advance(TimeSpan.FromMinutes(2));
            using HttpResponseMessage limitedResend = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await EmailChangeFlow.RequestAsync(fixture, other, "other-new@example.test").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.Accepted, request.StatusCode);
            Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);
            using JsonDocument requestProblem = await ProblemAssert.HoldsAsync(limitedRequest, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limitedRequest.Headers.Contains("Retry-After"));
            using JsonDocument resendProblem = await ProblemAssert.HoldsAsync(limitedResend, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limitedResend.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.Accepted, otherAccount.StatusCode);
        }
    }

    [Fact]
    public async Task DeletionAttemptsAreLimitedPerAccountWithRetryAfterAndTheGrantIsKept()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Limit("AccountDeletion", permitLimit: 1));
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "deletion-limited@example.test", platformAdministrator: false).ConfigureAwait(true);
            using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "deletion-other@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage mismatch = await AccountDeletionFlow.DeleteAsync(fixture, account, "someone-else@example.test").ConfigureAwait(true);
            using HttpResponseMessage limited = await AccountDeletionFlow.DeleteAsync(fixture, account, "deletion-limited@example.test").ConfigureAwait(true);
            using HttpResponseMessage otherAccount = await AccountDeletionFlow.DeleteAsync(fixture, other, "someone-else@example.test").ConfigureAwait(true);

            using JsonDocument mismatchProblem = await ProblemAssert.HoldsAsync(mismatch, HttpStatusCode.BadRequest, "account.deletion.emailMismatch").ConfigureAwait(true);
            using JsonDocument limitedProblem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limited.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.BadRequest, otherAccount.StatusCode);
            Assert.Equal(Core.Features.Accounts.AccountStatus.Active, (await AccountDeletionFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Status);
        }
    }

    [Theory]
    [InlineData("PUT", NamePath, "name")]
    [InlineData("PUT", LanguagePath, "language")]
    [InlineData("PUT", AppearancePath, "appearance")]
    [InlineData("PUT", PhotoPath, "photo")]
    [InlineData("DELETE", PhotoPath, "photo-removal")]
    [InlineData("POST", EmailChangeFlow.Path, "email-change")]
    [InlineData("POST", EmailChangeFlow.ResendPath, "email-change-resend")]
    [InlineData("POST", EmailChangeFlow.ConfirmationPath, "email-change-confirmation")]
    [InlineData("DELETE", AccountDeletionFlow.Path, "deletion")]
    public async Task UnreachableValkeyAnswers503AndChangesNothingOnEveryAccountRoute(string method, string path, string label)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ConnectionStrings:valkey"] = "127.0.0.1:1" });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, $"{label}-down@example.test", platformAdministrator: false).ConfigureAwait(true);
            Guid grantId = await EmailChangeFlow.GrantAsync(fixture, account.AccountId).ConfigureAwait(true);

            using HttpResponseMessage response = await Send(account, method, path, grantId).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "rateLimit.unavailable").ConfigureAwait(true);
            Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
            Assert.Equal(1, (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).ProfileVersion);
            Assert.Equal(Core.Features.Accounts.AccountStatus.Active, (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Status);
            Assert.Empty(await AuditActionsAsync(fixture).ConfigureAwait(true));
        }
    }

    private static Dictionary<string, string?> Limit(string policy, int permitLimit)
    {
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            [$"RateLimiting:{policy}:PermitLimit"] = permitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture),
            [$"RateLimiting:{policy}:Window"] = "00:00:30",
        };
    }

    private static async Task<HttpResponseMessage> Send(SeededAccount account, string method, string path, Guid grantId)
    {
        if (string.Equals(path, PhotoPath, StringComparison.Ordinal) && string.Equals(method, "PUT", StringComparison.Ordinal))
        {
            return await LogoRequests.UploadToAsync(account, path, LogoRequests.Png(), "1").ConfigureAwait(false);
        }

        object body = path switch
        {
            NamePath => new { name = "Never Applied" },
            LanguagePath => new { language = "es" },
            AppearancePath => new { appearance = "Dark" },
            EmailChangeFlow.Path => new { grantId, email = "never-applied@example.test" },
            EmailChangeFlow.ConfirmationPath => new { code = "042917" },
            AccountDeletionFlow.Path => new { grantId, email = "never-applied@example.test" },
            _ => new { },
        };

        return await account.Session.RequestAsync(new HttpMethod(method), path, body, ifMatch: path is NamePath or PhotoPath ? "1" : null).ConfigureAwait(false);
    }

    private static async Task<IReadOnlyList<string>> AuditActionsAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            List<AuditEntry> entries = await platform.AuditEntries.AsNoTracking().Where(entry => entry.Action != AuditActions.SignedIn).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);

            return [.. entries.Select(entry => entry.Action)];
        }
    }
}