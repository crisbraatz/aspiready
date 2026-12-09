using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Organizations;

[Trait("Category", "Integration")]
public sealed class OrganizationSuspensionAccessTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EveryOrganizationRouteIsGoneForMembersWhileSuspendedAndWorksAgainAfterReactivation()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("member@example.test").ConfigureAwait(true);
        using SeededAccount platform = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "platform-admin@example.test").ConfigureAwait(true);
        Guid organizationId = scenario.OrganizationId;
        Guid memberId = member.AccountId;
        string basePath = $"/api/organizations/{organizationId}";
        SeededAccount administrator = scenario.Administrator;
        using HttpResponseMessage upload = await LogoRequests.UploadAsync(administrator, organizationId, LogoRequests.Png(), OrganizationStatusSupport.IfMatch(await OrganizationStatusSupport.ReadAsync(fixture, organizationId).ConfigureAwait(true))).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        Guid logo = (await OrganizationStatusSupport.ReadAsync(fixture, organizationId).ConfigureAwait(true)).LogoObjectId!.Value;
        SeededInvitation invitation = await MemberInvitationSeed.AddAsync(fixture, organizationId, "invitee@example.test").ConfigureAwait(true);

        OrganizationRoute[] routes = Routes(basePath, memberId, logo, "new@example.test");

        await AssertRoutesAsync(administrator, member, routes, available: true).ConfigureAwait(true);
        await AssertExchangeAsync(scenario.Api, invitation, HttpStatusCode.OK, code: null).ConfigureAwait(true);

        await SuspendAsync(fixture, platform, organizationId).ConfigureAwait(true);

        await AssertRoutesAsync(administrator, member, routes, available: false).ConfigureAwait(true);
        await AssertMutationsGoneAsync(administrator, member, organizationId).ConfigureAwait(true);

        using HttpResponseMessage mine = await member.Session.GetAsync("/api/organizations").ConfigureAwait(true);
        using JsonDocument mineBody = JsonDocument.Parse(await mine.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        Assert.Empty(mineBody.RootElement.GetProperty("items").EnumerateArray());

        await AssertPlatformStillReadsAsync(platform, organizationId, memberId, logo).ConfigureAwait(true);
        await ReactivateAsync(fixture, platform, organizationId).ConfigureAwait(true);

        await AssertRoutesAsync(administrator, member, Routes(basePath, memberId, logo, "after@example.test"), available: true).ConfigureAwait(true);
        await AssertExchangeAsync(scenario.Api, invitation, HttpStatusCode.OK, code: null).ConfigureAwait(true);
    }

    private static OrganizationRoute[] Routes(string basePath, Guid memberId, Guid logo, string inviteEmail)
    {
        return
        [
            new(Method: "GET", Path: basePath, Body: null, MemberCanUse: false),
            new(Method: "GET", Path: $"{basePath}/members", Body: null, MemberCanUse: true),
            new(Method: "GET", Path: $"{basePath}/members/{memberId}", Body: null, MemberCanUse: true),
            new(Method: "GET", Path: $"{basePath}/blocked-members", Body: null, MemberCanUse: false),
            new(Method: "GET", Path: $"{basePath}/invitations", Body: null, MemberCanUse: false),
            new(Method: "POST", Path: $"{basePath}/invitations", Body: new { email = inviteEmail, role = "member", language = "en" }, MemberCanUse: false),
            new(Method: "GET", Path: $"{basePath}/logo?v={logo}", Body: null, MemberCanUse: true),
        ];
    }

    private static async Task AssertRoutesAsync(SeededAccount administrator, SeededAccount member, OrganizationRoute[] routes, bool available)
    {
        foreach (OrganizationRoute route in routes)
        {
            foreach (SeededAccount account in new[] { administrator, member })
            {
                using HttpResponseMessage response = await account.Session.RequestAsync(new HttpMethod(route.Method), route.Path, route.Body).ConfigureAwait(false);

                if (!available)
                {
                    using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(false);
                }
                else if (account == administrator || route.MemberCanUse)
                {
                    Assert.True(response.IsSuccessStatusCode, $"{route.Method} {route.Path} answered {(int)response.StatusCode}");
                }
                else
                {
                    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
                }
            }
        }
    }

    private static async Task AssertMutationsGoneAsync(SeededAccount administrator, SeededAccount member, Guid organizationId)
    {
        string basePath = $"/api/organizations/{organizationId}";

        using HttpResponseMessage rename = await administrator.Session.RequestAsync(HttpMethod.Put, $"{basePath}/name", new { name = "Renamed" }, ifMatch: "1").ConfigureAwait(false);
        using HttpResponseMessage removeLogo = await administrator.Session.RequestAsync(HttpMethod.Delete, $"{basePath}/logo", ifMatch: "1").ConfigureAwait(false);
        using HttpResponseMessage configure = await administrator.Session.PostAsync($"{basePath}/configuration", new { name = "Configured" }).ConfigureAwait(false);
        using HttpResponseMessage memberRename = await member.Session.RequestAsync(HttpMethod.Put, $"{basePath}/name", new { name = "Renamed" }, ifMatch: "1").ConfigureAwait(false);
        using HttpResponseMessage logoUpload = await LogoRequests.UploadAsync(administrator, organizationId, LogoRequests.Png(), "1").ConfigureAwait(false);

        foreach (HttpResponseMessage response in new[] { rename, removeLogo, configure, memberRename, logoUpload })
        {
            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(false);
        }
    }

    private static async Task AssertExchangeAsync(ApiFactory api, SeededInvitation invitation, HttpStatusCode expected, string? code)
    {
        using ApiSession invitee = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(invitee, invitation.Token).ConfigureAwait(false);

        if (code is null)
        {
            Assert.Equal(expected, exchange.StatusCode);
        }
        else
        {
            using JsonDocument problem = await ProblemAssert.HoldsAsync(exchange, expected, code).ConfigureAwait(false);
        }
    }

    private static async Task AssertPlatformStillReadsAsync(SeededAccount platform, Guid organizationId, Guid memberId, Guid logo)
    {
        using HttpResponseMessage detail = await platform.Session.GetAsync($"/api/platform/organizations/{organizationId}").ConfigureAwait(false);
        using HttpResponseMessage members = await platform.Session.GetAsync($"/api/platform/organizations/{organizationId}/members").ConfigureAwait(false);
        using HttpResponseMessage invitations = await platform.Session.GetAsync($"/api/platform/organizations/{organizationId}/invitations").ConfigureAwait(false);
        using HttpResponseMessage logoResponse = await platform.Session.GetAsync($"/api/organizations/{organizationId}/logo?v={logo}").ConfigureAwait(false);
        using HttpResponseMessage accountOrganizations = await platform.Session.GetAsync($"/api/platform/accounts/{memberId}/organizations").ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal(HttpStatusCode.OK, members.StatusCode);
        Assert.Equal(HttpStatusCode.OK, invitations.StatusCode);
        Assert.Equal(HttpStatusCode.OK, logoResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, accountOrganizations.StatusCode);
    }

    private static async Task SuspendAsync(IntegrationFixture fixture, SeededAccount platform, Guid organizationId)
    {
        Organization organization = await OrganizationStatusSupport.ReadAsync(fixture, organizationId).ConfigureAwait(false);
        using HttpResponseMessage response = await OrganizationStatusSupport.SuspendAsync(platform.Session, organizationId, OrganizationStatusSupport.IfMatch(organization)).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static async Task ReactivateAsync(IntegrationFixture fixture, SeededAccount platform, Guid organizationId)
    {
        Organization organization = await OrganizationStatusSupport.ReadAsync(fixture, organizationId).ConfigureAwait(false);
        using HttpResponseMessage response = await OrganizationStatusSupport.ReactivateAsync(platform.Session, organizationId, OrganizationStatusSupport.IfMatch(organization)).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}