using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Profile.Photo;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Tests.Features.Accounts.Profile.Photo.UploadAccountPhoto;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Infrastructure.Storage;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Profile.Photo.RemoveAccountPhoto;

[Trait("Category", "Integration")]
public sealed class RemoveAccountPhotoTests : IAsyncLifetime
{
    private const string Path = UploadAccountPhotoTests.Path;

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task RemovingClearsThePhotoBumpsTheVersionAuditsItAndDeletesTheObjectThroughTheWorker()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-remove@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage upload = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "1").ConfigureAwait(true);
        Guid photo = (await UploadAccountPhotoTests.PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true))!.Value;

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Delete, Path, ifMatch: "2").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account stored = await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == account.AccountId, cancellationToken).ConfigureAwait(true);

            Assert.Null(stored.PhotoObjectId);
            Assert.Null(stored.PhotoContentType);
            Assert.Equal(3, stored.ProfileVersion);
        }

        Assert.Equal(1, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.AccountPhotoRemoved, cancellationToken).ConfigureAwait(true));
        ObjectStorage storage = StorageTestSupport.Create(fixture);
        await Eventually.HoldsAsync(async () => await storage.OpenReadAsync(AccountPhoto.ObjectKey(account.AccountId, photo), cancellationToken).ConfigureAwait(false) is null, "the photo object is deleted").ConfigureAwait(true);
    }

    [Fact]
    public async Task RemovingWhenThereIsNoPhotoSucceedsWithoutAChangeOrAnAuditEntry()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-remove-none@example.test", platformAdministrator: false).ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Delete, Path, ifMatch: "1").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.AccountPhotoRemoved, cancellationToken).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("0")]
    [InlineData("7")]
    public async Task AMissingOrStaleVersionAnswers412AndKeepsThePhoto(string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-remove-stale@example.test", platformAdministrator: false).ConfigureAwait(true);
        using HttpResponseMessage upload = await LogoRequests.UploadToAsync(account, Path, LogoRequests.Png(), "1").ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Delete, Path, ifMatch: ifMatch).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "account.versionMismatch").ConfigureAwait(true);
        Guid? stored = await UploadAccountPhotoTests.PhotoVersionAsync(fixture, account.AccountId).ConfigureAwait(true);
        Assert.True(stored.HasValue);
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.RequestAsync(HttpMethod.Delete, Path, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }
}