using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Images;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Profile.Photo;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Infrastructure.Storage;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Profile.Photo.UploadAccountPhoto;

[Trait("Category", "Integration")]
public sealed class UploadAccountPhotoTests : IAsyncLifetime
{
    internal const string Path = "/api/account/photo";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("png", "image/png")]
    [InlineData("jpeg", "image/jpeg")]
    [InlineData("webp", "image/webp")]
    public async Task EachSupportedFormatIsStoredWithTheTypeDecidedByItsBytesWhateverTheHeaderSays(string format, string expectedType)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-upload@example.test", platformAdministrator: false).ConfigureAwait(true);
        byte[] content = format switch
        {
            "png" => LogoRequests.Png(),
            "jpeg" => LogoRequests.Jpeg(),
            _ => LogoRequests.WebP(),
        };

        using HttpResponseMessage response = await LogoRequests.UploadToAsync(account, Path, content, "1", contentType: string.Equals(format, "jpeg", StringComparison.Ordinal) ? "image/png" : "image/jpeg").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Guid photoVersion = body.RootElement.GetProperty("photoVersion").GetGuid();

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account stored = await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == account.AccountId, cancellationToken).ConfigureAwait(true);
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.AccountPhotoChanged, cancellationToken).ConfigureAwait(true);

            Assert.Equal(photoVersion, stored.PhotoObjectId);
            Assert.Equal(expectedType, stored.PhotoContentType);
            Assert.Equal(2, stored.ProfileVersion);
            Assert.Equal(account.AccountId, entry.ActorAccountId);
            Assert.Equal(account.AccountId, entry.SubjectId);
            Assert.Null(entry.OrganizationId);
        }

        using StoredObject? file = await StorageTestSupport.Create(fixture).OpenReadAsync(AccountPhoto.ObjectKey(account.AccountId, photoVersion), cancellationToken).ConfigureAwait(true);
        Assert.NotNull(file);
        Assert.Equal(expectedType, file.ContentType);
        Assert.Equal(content.Length, file.Length);
    }

    [Fact]
    public async Task ReplacingThePhotoDeletesThePreviousObjectThroughTheWorker()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-replace@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage first = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "1").ConfigureAwait(true);
        Guid firstVersion = await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true) ?? Guid.Empty;

        using HttpResponseMessage second = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Jpeg(), "2").ConfigureAwait(true);
        Guid secondVersion = await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true) ?? Guid.Empty;

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.NotEqual(firstVersion, secondVersion);
        ObjectStorage storage = StorageTestSupport.Create(fixture);
        await Eventually.HoldsAsync(async () => await storage.OpenReadAsync(AccountPhoto.ObjectKey(account.AccountId, firstVersion), cancellationToken).ConfigureAwait(false) is null, "the previous photo object is deleted").ConfigureAwait(true);
        using StoredObject? current = await storage.OpenReadAsync(AccountPhoto.ObjectKey(account.AccountId, secondVersion), cancellationToken).ConfigureAwait(true);
        Assert.NotNull(current);
    }

    [Fact]
    public async Task AStaleVersionKeepsThePreviousObjectAndStoresNothingNew()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-stale-keep@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage first = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "1").ConfigureAwait(true);
        Guid firstVersion = await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true) ?? Guid.Empty;

        using HttpResponseMessage stale = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Jpeg(), "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(stale, HttpStatusCode.PreconditionFailed, "account.versionMismatch").ConfigureAwait(true);
        await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(true);
        using StoredObject? kept = await StorageTestSupport.Create(fixture).OpenReadAsync(AccountPhoto.ObjectKey(account.AccountId, firstVersion), cancellationToken).ConfigureAwait(true);
        Assert.NotNull(kept);
        Assert.Equal(firstVersion, await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnImageOverOneMegabyteAnswers400TooLargeDeclaredOrChunkedAndStoresNothing(bool chunked)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-large@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(ImageFormat.MaxBytes + 1), "1", chunked: chunked).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "account.photo.tooLarge").ConfigureAwait(true);
        Assert.Null(await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheLimitItselfIsAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-limit@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(ImageFormat.MaxBytes), "1").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData("gif")]
    [InlineData("svg")]
    [InlineData("empty")]
    public async Task AnUnsupportedImageAnswers400EvenWithAPngContentType(string kind)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-unsupported@example.test", platformAdministrator: false).ConfigureAwait(true);
        byte[] content = kind switch
        {
            "gif" => LogoRequests.Gif(),
            "svg" => "<svg xmlns=\"http://www.w3.org/2000/svg\"></svg>"u8.ToArray(),
            _ => [],
        };

        using HttpResponseMessage response = await LogoRequests.UploadToAsync(account, Path, content, "1", contentType: "image/png").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "account.photo.unsupported").ConfigureAwait(true);
        Assert.Null(await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-number")]
    [InlineData("5")]
    public async Task AMissingMalformedOrStaleVersionAnswers412(string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-stale@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), ifMatch).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "account.versionMismatch").ConfigureAwait(true);
        Assert.Null(await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.AccountPhotoChanged, TestContext.Current.CancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousRequestIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.RequestAsync(HttpMethod.Put, Path, body: null, withAntiforgery: false, ifMatch: "1").ConfigureAwait(true);

        Assert.True(response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ARequestWithoutTheAntiforgeryTokenAnswers400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-csrf@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Put, Path, body: null, withAntiforgery: false, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Null(await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task WhenTheStorageIsDownTheUploadAnswers503AndNothingChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Storage:ServiceUrl"] = "http://127.0.0.1:9" });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-down@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage response = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "1").ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "storage.unavailable").ConfigureAwait(true);
            Assert.Null(await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true));
            Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.AccountPhotoChanged, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task OnlyTheSignedInAccountChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-actor@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-other@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "1").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Guid? stored = await PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true);
        Assert.True(stored.HasValue);
        Assert.Null(await PhotoVersionAsync(fixture, other.AccountId).ConfigureAwait(true));
    }

    [Fact]
    public async Task UploadsAreLimitedPerAccountIndependentlyOfOtherProfileChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:PhotoUploads:PermitLimit"] = "2",
            ["RateLimiting:PhotoUploads:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-limited@example.test", platformAdministrator: false).ConfigureAwait(true);

            using HttpResponseMessage one = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "9").ConfigureAwait(true);
            using HttpResponseMessage two = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "9").ConfigureAwait(true);
            using HttpResponseMessage three = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "9").ConfigureAwait(true);
            using HttpResponseMessage removal = await account.Session.RequestAsync(HttpMethod.Delete, Path, ifMatch: "9").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.PreconditionFailed, one.StatusCode);
            Assert.Equal(HttpStatusCode.PreconditionFailed, two.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(three, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(three.Headers.Contains("Retry-After"));
            Assert.Equal(HttpStatusCode.PreconditionFailed, removal.StatusCode);
        }
    }

    internal static async Task<Guid?> PhotoVersionAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().Where(account => account.Id == accountId).Select(account => account.PhotoObjectId).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}