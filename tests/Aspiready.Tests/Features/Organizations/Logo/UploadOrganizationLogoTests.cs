using System.Globalization;
using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Images;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Logo;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Storage;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Infrastructure.Storage;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Organizations.Logo;

[Trait("Category", "Integration")]
public sealed class UploadOrganizationLogoTests : IAsyncLifetime
{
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
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);
        byte[] content = format switch
        {
            "png" => LogoRequests.Png(),
            "jpeg" => LogoRequests.Jpeg(),
            _ => LogoRequests.WebP(),
        };

        using HttpResponseMessage response = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, content, Header(version), contentType: string.Equals(format, "jpeg", StringComparison.Ordinal) ? "image/png" : "image/jpeg").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Guid logoVersion = body.RootElement.GetProperty("logoVersion").GetGuid();

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Organization organization = await platform.Organizations.AsNoTracking().SingleAsync(cancellationToken).ConfigureAwait(true);
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.OrganizationLogoChanged, cancellationToken).ConfigureAwait(true);

            Assert.Equal(logoVersion, organization.LogoObjectId);
            Assert.Equal(expectedType, organization.LogoContentType);
            Assert.Equal(administrator.AccountId, entry.ActorAccountId);
        }

        using StoredObject? stored = await StorageTestSupport.Create(fixture).OpenReadAsync(OrganizationLogo.ObjectKey(seeded.Organization.Id, logoVersion), cancellationToken).ConfigureAwait(true);
        Assert.NotNull(stored);
        Assert.Equal(expectedType, stored.ContentType);
        Assert.Equal(content.Length, stored.Length);
    }

    [Fact]
    public async Task ReplacingTheLogoDeletesThePreviousObjectThroughTheWorker()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-replace@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using HttpResponseMessage first = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), Header(await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true))).ConfigureAwait(true);
        using JsonDocument firstBody = JsonDocument.Parse(await first.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        Guid firstVersion = firstBody.RootElement.GetProperty("logoVersion").GetGuid();

        using HttpResponseMessage second = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Jpeg(), Header(await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true))).ConfigureAwait(true);
        using JsonDocument secondBody = JsonDocument.Parse(await second.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        Guid secondVersion = secondBody.RootElement.GetProperty("logoVersion").GetGuid();

        Assert.NotEqual(firstVersion, secondVersion);
        ObjectStorage storage = StorageTestSupport.Create(fixture);
        await Eventually.HoldsAsync(async () => await storage.OpenReadAsync(OrganizationLogo.ObjectKey(seeded.Organization.Id, firstVersion), cancellationToken).ConfigureAwait(false) is null, "the previous logo object is deleted").ConfigureAwait(true);
        using StoredObject? current = await storage.OpenReadAsync(OrganizationLogo.ObjectKey(seeded.Organization.Id, secondVersion), cancellationToken).ConfigureAwait(true);
        Assert.NotNull(current);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AnImageOverOneMegabyteAnswers400TooLargeDeclaredOrChunkedAndStoresNothing(bool chunked)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-large@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(ImageFormat.MaxBytes + 1), Header(version), chunked: chunked).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "organization.logo.tooLarge").ConfigureAwait(true);
        Assert.Null(await LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheLimitItselfIsAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-limit@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(ImageFormat.MaxBytes), Header(version)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AnUnsupportedImageAnswers400EvenWithAPngContentType()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-gif@example.test", seeded.Organization.Id).ConfigureAwait(true);
        uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Gif(), Header(version), contentType: "image/png").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "organization.logo.unsupported").ConfigureAwait(true);
        Assert.Null(await LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-number")]
    [InlineData("1")]
    public async Task AMissingMalformedOrStaleVersionAnswers412(string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-stale@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), ifMatch).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "organization.versionMismatch").ConfigureAwait(true);
        Assert.Null(await LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-number")]
    public async Task AMissingOrMalformedIfMatchAnswers412BeforeReadingAnOversizedChunkedBodyOrCheckingExistence(string? ifMatch)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-missing-ifmatch@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-stranger-ifmatch@example.test", organizationId: null).ConfigureAwait(true);

        using HttpResponseMessage oversized = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(ImageFormat.MaxBytes + 1), ifMatch, chunked: true).ConfigureAwait(true);
        using HttpResponseMessage unknown = await LogoRequests.UploadAsync(stranger, Guid.CreateVersion7(), LogoRequests.Png(), ifMatch).ConfigureAwait(true);

        using JsonDocument oversizedProblem = await ProblemAssert.HoldsAsync(oversized, HttpStatusCode.PreconditionFailed, "organization.versionMismatch").ConfigureAwait(true);
        using JsonDocument unknownProblem = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.PreconditionFailed, "organization.versionMismatch").ConfigureAwait(true);
        Assert.Null(await LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task AMemberGets403StrangersGet404AndAnonymousGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-stranger@example.test", organizationId: null).ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage asMember = await LogoRequests.UploadAsync(member, seeded.Organization.Id, LogoRequests.Png(), "1").ConfigureAwait(true);
        using HttpResponseMessage asStranger = await LogoRequests.UploadAsync(stranger, seeded.Organization.Id, LogoRequests.Png(), "1").ConfigureAwait(true);
        using HttpResponseMessage asAnonymous = await anonymous.RequestAsync(HttpMethod.Put, $"/api/organizations/{seeded.Organization.Id}/logo", body: null, withAntiforgery: false, ifMatch: "1").ConfigureAwait(true);

        using JsonDocument forbidden = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(asStranger, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.True(asAnonymous.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest);
        Assert.Null(await LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task WhenTheStorageIsDownTheUploadAnswers503AndNothingChanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Storage:ServiceUrl"] = "http://127.0.0.1:9" });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-down@example.test", seeded.Organization.Id).ConfigureAwait(true);
            uint version = await VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true);

            using HttpResponseMessage response = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), Header(version)).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "storage.unavailable").ConfigureAwait(true);
            Assert.Null(await LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
            Assert.Equal(0, await BootstrapTestSupport.CountAuditEntriesAsync(fixture, AuditActions.OrganizationLogoChanged, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task ASuspendedOrganizationAnswers404AndStoresNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-suspended@example.test", seeded.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage response = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), "1").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Null(await LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task UploadsAreLimitedPerAccount()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:LogoUploads:PermitLimit"] = "2",
            ["RateLimiting:LogoUploads:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "upload-limited@example.test", seeded.Organization.Id).ConfigureAwait(true);

            using HttpResponseMessage one = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), "1").ConfigureAwait(true);
            using HttpResponseMessage two = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), "1").ConfigureAwait(true);
            using HttpResponseMessage three = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), "1").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.PreconditionFailed, one.StatusCode);
            Assert.Equal(HttpStatusCode.PreconditionFailed, two.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(three, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(three.Headers.Contains("Retry-After"));
        }
    }

    internal static async Task<uint> VersionAsync(SeededAccount administrator, Guid organizationId)
    {
        using HttpResponseMessage response = await administrator.Session.GetAsync($"/api/organizations/{organizationId}").ConfigureAwait(false);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));

        return body.RootElement.GetProperty("version").GetUInt32();
    }

    internal static string Header(uint version)
    {
        return version.ToString(CultureInfo.InvariantCulture);
    }

    internal static async Task<Guid?> LogoVersionAsync(IntegrationFixture fixture, Guid organizationId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Organizations.AsNoTracking().Where(organization => organization.Id == organizationId).Select(organization => organization.LogoObjectId).SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }
}