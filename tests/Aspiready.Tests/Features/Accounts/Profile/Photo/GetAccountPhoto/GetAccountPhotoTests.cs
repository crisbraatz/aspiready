using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Features.Accounts.Profile.Photo.UploadAccountPhoto;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Profile.Photo.GetAccountPhoto;

[Trait("Category", "Integration")]
public sealed class GetAccountPhotoTests : IAsyncLifetime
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

    [Fact]
    public async Task TheAccountItselfAColleagueAndAPlatformAdministratorReceiveTheImageWithTheDeliveryHeaders()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount owner = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-owner@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount colleague = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-colleague@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount platformAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-platform@example.test", organizationId: null, platformAdministrator: true).ConfigureAwait(true);
        byte[] image = LogoRequests.WebP(300);
        string path = await UploadAsync(fixture, owner, image).ConfigureAwait(true);

        foreach (SeededAccount viewer in new[] { owner, colleague, platformAdministrator })
        {
            using HttpResponseMessage response = await viewer.Session.GetAsync(path).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
            Assert.Equal("inline", response.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal("default-src 'none'; sandbox", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
            Assert.Equal("private, max-age=31536000, immutable", response.Headers.NonValidated["Cache-Control"].ToString());
            Assert.Equal(image.Length, response.Content.Headers.ContentLength);
            Assert.Equal(image, await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task ABlockedMemberPhotoIsSeenByTheAdministratorsOfTheOrganizationOnly()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount blocked = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-blocked@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-blocked-admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-blocked-member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        string path = await UploadAsync(fixture, blocked, LogoRequests.Png()).ConfigureAwait(true);
        await SetMembershipStatusAsync(fixture, blocked.AccountId, seeded.Organization.Id, MembershipStatus.Blocked).ConfigureAwait(true);

        using HttpResponseMessage asAdministrator = await administrator.Session.GetAsync(path).ConfigureAwait(true);
        using HttpResponseMessage asMember = await member.Session.GetAsync(path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, asAdministrator.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(asMember, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task ARemovedMembershipOfTheTargetOrOfTheViewerEndsTheAccess()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount owner = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-removed-owner@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount colleague = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-removed-colleague@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        string path = await UploadAsync(fixture, owner, LogoRequests.Png()).ConfigureAwait(true);
        using HttpResponseMessage before = await colleague.Session.GetAsync(path).ConfigureAwait(true);

        await SetMembershipStatusAsync(fixture, owner.AccountId, seeded.Organization.Id, MembershipStatus.Removed).ConfigureAwait(true);
        using HttpResponseMessage targetRemoved = await colleague.Session.GetAsync(path).ConfigureAwait(true);
        await SetMembershipStatusAsync(fixture, owner.AccountId, seeded.Organization.Id, MembershipStatus.Active).ConfigureAwait(true);
        await SetMembershipStatusAsync(fixture, colleague.AccountId, seeded.Organization.Id, MembershipStatus.Removed).ConfigureAwait(true);
        using HttpResponseMessage viewerRemoved = await colleague.Session.GetAsync(path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        using JsonDocument first = await ProblemAssert.HoldsAsync(targetRemoved, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(viewerRemoved, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAccountOfAnotherOrganizationAndASuspendedOrganizationAnswer404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization acme = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization beta = await OrganizationSeed.SeedAsync(fixture, "Beta", "other-responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization suspended = await OrganizationSeed.SeedAsync(fixture, "Gamma", "gamma-responsible@example.test", provisioned: true, status: OrganizationStatus.Suspended).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount owner = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-scope-owner@example.test", acme.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount outsider = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-scope-outsider@example.test", beta.Organization.Id).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-scope-stranger@example.test", organizationId: null).ConfigureAwait(true);
        using SeededAccount quiet = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-scope-quiet@example.test", suspended.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount quietColleague = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-scope-quiet-colleague@example.test", suspended.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        string path = await UploadAsync(fixture, owner, LogoRequests.Png()).ConfigureAwait(true);
        string suspendedPath = await UploadAsync(fixture, quiet, LogoRequests.Png()).ConfigureAwait(true);

        using HttpResponseMessage asOutsider = await outsider.Session.GetAsync(path).ConfigureAwait(true);
        using HttpResponseMessage asStranger = await stranger.Session.GetAsync(path).ConfigureAwait(true);
        using HttpResponseMessage inSuspended = await quietColleague.Session.GetAsync(suspendedPath).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(asOutsider, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(asStranger, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(inSuspended, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task AColleagueInAnotherOrganizationOfTheOwnerStillSeesThePhotoThroughTheSharedOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization acme = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        SeededOrganization beta = await OrganizationSeed.SeedAsync(fixture, "Beta", "other-responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount owner = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-two-owner@example.test", acme.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount viewer = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-two-viewer@example.test", beta.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        await OrganizationMembershipSeed.AddAsync(fixture, owner.AccountId, beta.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        string path = await UploadAsync(fixture, owner, LogoRequests.Jpeg()).ConfigureAwait(true);

        using HttpResponseMessage response = await viewer.Session.GetAsync(path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task AStaleVersionAMissingVersionAndAMissingPhotoAnswerTheSame404AsAStranger()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount owner = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-same-owner@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount colleague = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-same-colleague@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "photo-same-stranger@example.test", organizationId: null).ConfigureAwait(true);
        string baseAddress = $"/api/accounts/{owner.AccountId}/photo";
        using HttpResponseMessage withoutPhoto = await colleague.Session.GetAsync($"{baseAddress}?v={Guid.NewGuid()}").ConfigureAwait(true);
        string path = await UploadAsync(fixture, owner, LogoRequests.Png()).ConfigureAwait(true);

        using HttpResponseMessage stale = await colleague.Session.GetAsync($"{baseAddress}?v={Guid.NewGuid()}").ConfigureAwait(true);
        using HttpResponseMessage withoutVersion = await colleague.Session.GetAsync(baseAddress).ConfigureAwait(true);
        using HttpResponseMessage asStranger = await stranger.Session.GetAsync(path).ConfigureAwait(true);
        using HttpResponseMessage unknownAccount = await colleague.Session.GetAsync($"/api/accounts/{Guid.NewGuid()}/photo?v={Guid.NewGuid()}").ConfigureAwait(true);

        string expected = await ProblemAssert.BodyWithoutTraceAsync(asStranger).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NotFound, asStranger.StatusCode);
        Assert.Equal(expected, await ProblemAssert.BodyWithoutTraceAsync(withoutPhoto).ConfigureAwait(true));
        Assert.Equal(expected, await ProblemAssert.BodyWithoutTraceAsync(stale).ConfigureAwait(true));
        Assert.Equal(expected, await ProblemAssert.BodyWithoutTraceAsync(withoutVersion).ConfigureAwait(true));
        Assert.Equal(expected, await ProblemAssert.BodyWithoutTraceAsync(unknownAccount).ConfigureAwait(true));
    }

    [Fact]
    public async Task ADeletedAccountPhotoAnswers404EvenToPlatformAdministrators()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount owner = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-deleted@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount platformAdministrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-deleted-platform@example.test").ConfigureAwait(true);
        string path = await UploadAsync(fixture, owner, LogoRequests.Png()).ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.Users.Where(account => account.Id == owner.AccountId).ExecuteUpdateAsync(setters => setters.SetProperty(account => account.Status, AccountStatus.Deleted), TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        using HttpResponseMessage response = await platformAdministrator.Session.GetAsync(path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "account.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task WithoutASessionItAnswers401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync($"/api/accounts/{Guid.NewGuid()}/photo").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task WhenTheStorageIsDownTheImageAnswers503()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory working = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount owner = await PlatformAdministratorSeed.SignedInAsync(fixture, working, "photo-storage-down@example.test", platformAdministrator: false).ConfigureAwait(true);
        string path = await UploadAsync(fixture, owner, LogoRequests.Png()).ConfigureAwait(true);
        ApiFactory broken = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["Storage:ServiceUrl"] = "http://127.0.0.1:9" });
        await using (broken.ConfigureAwait(true))
        {
            StartedDeviceSession started = await SessionSeed.StartAsync(fixture, owner.AccountId).ConfigureAwait(true);
            using SeededAccount same = new(broken, owner.AccountId, started.Token);
            await same.Session.RefreshAntiforgeryAsync().ConfigureAwait(true);

            using HttpResponseMessage response = await same.Session.GetAsync(path).ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.ServiceUnavailable, "storage.unavailable").ConfigureAwait(true);
        }
    }

    private static async Task<string> UploadAsync(IntegrationFixture fixture, SeededAccount owner, byte[] image)
    {
        using HttpResponseMessage upload = await LogoRequests.UploadToAsync(owner, UploadAccountPhotoTests.Path, image, "1").ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        Guid version = (await UploadAccountPhotoTests.PhotoVersionAsync(fixture, owner.AccountId).ConfigureAwait(false))!.Value;

        return $"/api/accounts/{owner.AccountId}/photo?v={version}";
    }

    private static async Task SetMembershipStatusAsync(IntegrationFixture fixture, Guid accountId, Guid organizationId, MembershipStatus status)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.Memberships
                .Where(membership => membership.AccountId == accountId && membership.OrganizationId == organizationId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(membership => membership.Status, status), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}