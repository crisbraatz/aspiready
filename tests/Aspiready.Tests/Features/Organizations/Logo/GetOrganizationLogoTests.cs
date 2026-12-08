using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Logo;

[Trait("Category", "Integration")]
public sealed class GetOrganizationLogoTests : IAsyncLifetime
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
    public async Task MembersAndPlatformAdministratorsReceiveTheImageWithTheDeliveryHeaders()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "logo-admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using SeededAccount member = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "logo-member@example.test", seeded.Organization.Id, MembershipRole.Member).ConfigureAwait(true);
        using SeededAccount platformAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "logo-platform@example.test", organizationId: null, platformAdministrator: true).ConfigureAwait(true);
        byte[] image = LogoRequests.WebP(300);
        using HttpResponseMessage upload = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, image, UploadOrganizationLogoTests.Header(await UploadOrganizationLogoTests.VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true))).ConfigureAwait(true);
        Guid logo = (await UploadOrganizationLogoTests.LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true))!.Value;
        string path = $"/api/organizations/{seeded.Organization.Id}/logo?v={logo}";

        foreach (SeededAccount account in new[] { administrator, member, platformAdministrator })
        {
            using HttpResponseMessage response = await account.Session.GetAsync(path).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("image/webp", response.Content.Headers.ContentType?.MediaType);
            Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
            Assert.Equal("inline", response.Content.Headers.ContentDisposition?.DispositionType);
            Assert.Equal("default-src 'none'; sandbox", Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
            Assert.Equal("private, max-age=31536000, immutable", response.Headers.NonValidated["Cache-Control"].ToString());
            Assert.Equal(image, await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task StrangersAWrongVersionAndAMissingLogoAnswer404()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "logo404-admin@example.test", seeded.Organization.Id).ConfigureAwait(true);
        using SeededAccount stranger = await OrganizationMembershipSeed.SignedInAsync(fixture, api, "logo404-stranger@example.test", organizationId: null).ConfigureAwait(true);
        string path = $"/api/organizations/{seeded.Organization.Id}/logo";
        using HttpResponseMessage withoutLogo = await administrator.Session.GetAsync($"{path}?v={Guid.NewGuid()}").ConfigureAwait(true);
        using HttpResponseMessage upload = await LogoRequests.UploadAsync(administrator, seeded.Organization.Id, LogoRequests.Png(), UploadOrganizationLogoTests.Header(await UploadOrganizationLogoTests.VersionAsync(administrator, seeded.Organization.Id).ConfigureAwait(true))).ConfigureAwait(true);
        Guid logo = (await UploadOrganizationLogoTests.LogoVersionAsync(fixture, seeded.Organization.Id).ConfigureAwait(true))!.Value;

        using HttpResponseMessage asStranger = await stranger.Session.GetAsync($"{path}?v={logo}").ConfigureAwait(true);
        using HttpResponseMessage wrongVersion = await administrator.Session.GetAsync($"{path}?v={Guid.NewGuid()}").ConfigureAwait(true);
        using HttpResponseMessage noVersion = await administrator.Session.GetAsync(path).ConfigureAwait(true);

        using JsonDocument first = await ProblemAssert.HoldsAsync(withoutLogo, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument second = await ProblemAssert.HoldsAsync(asStranger, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument third = await ProblemAssert.HoldsAsync(wrongVersion, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument fourth = await ProblemAssert.HoldsAsync(noVersion, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task WithoutASessionItAnswers401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync($"/api/organizations/{Guid.NewGuid()}/logo").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}