using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure;

[Trait("Category", "Integration")]
public sealed class AntiforgeryTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);

        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TokenEndpointIssuesAReadableRequestTokenCookieAndAProtectedAntiforgeryCookie()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        string requestToken = session.LastSetCookies.Single(cookie => cookie.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
        string antiforgery = session.LastSetCookies.Single(cookie => cookie.StartsWith("__Host-aspiready-antiforgery=", StringComparison.Ordinal));

        Assert.DoesNotContain("httponly", requestToken, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", requestToken, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", requestToken, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", antiforgery, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", antiforgery, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", antiforgery, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task StateChangingRequestWithoutTheHeaderIsRejectedWithTheAntiforgeryCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync("/api/invitations/exchange", new { token = "irrelevant" }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task StateChangingRequestWithAWrongHeaderIsRejectedWithTheAntiforgeryCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri("/api/invitations/exchange", UriKind.Relative))
        {
            Content = JsonContent.Create(new { token = "irrelevant" }),
        };
        request.Headers.Add(ApiSession.AntiforgeryHeader, "not-the-issued-token");

        using HttpResponseMessage response = await session.SendAsync(request).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task StateChangingRequestWithoutAnyCookieIsRejectedWithTheAntiforgeryCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await session.PostAsync("/api/invitations/exchange", new { token = "irrelevant" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Theory]
    [InlineData("POST", "/api/auth/sign-in/passkey-options")]
    [InlineData("POST", "/api/auth/sign-in")]
    [InlineData("POST", "/api/auth/sign-in/challenge/code")]
    [InlineData("DELETE", "/api/auth/sign-in/challenge")]
    [InlineData("POST", "/api/auth/sign-out")]
    [InlineData("DELETE", "/api/account/sessions/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10")]
    [InlineData("POST", "/api/account/sessions/end-others")]
    [InlineData("POST", "/api/account/recovery-key/acknowledgment")]
    [InlineData("POST", "/api/account/grants")]
    [InlineData("POST", "/api/account/grants/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/passkey")]
    [InlineData("POST", "/api/account/grants/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/code")]
    [InlineData("POST", "/api/account/totp/enrollment")]
    [InlineData("POST", "/api/account/totp/enrollment/confirmation")]
    [InlineData("POST", "/api/account/totp/disable")]
    [InlineData("POST", "/api/account/recovery-key")]
    [InlineData("POST", "/api/auth/recovery")]
    [InlineData("POST", "/api/auth/recovery/code")]
    [InlineData("POST", "/api/auth/recovery/proof")]
    [InlineData("DELETE", "/api/auth/recovery")]
    [InlineData("POST", "/api/auth/recovery/passkey-creation-options")]
    [InlineData("POST", "/api/auth/recovery/passkey")]
    [InlineData("POST", "/api/auth/recovery/totp")]
    [InlineData("POST", "/api/auth/recovery/totp/confirmation")]
    [InlineData("POST", "/api/auth/recovery/completion")]
    public async Task EveryStateChangingRouteOfTheAuthenticationFeatureRejectsARequestWithoutTheAntiforgeryToken(string method, string path)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true)).ConfigureAwait(true);
        using HttpRequestMessage request = new(new HttpMethod(method), new Uri(path, UriKind.Relative)) { Content = JsonContent.Create(new { }) };

        using HttpResponseMessage response = await session.SendAsync(request).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Theory]
    [InlineData("POST", "/api/platform/accounts/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/block")]
    [InlineData("DELETE", "/api/platform/accounts/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/block")]
    [InlineData("POST", "/api/platform/accounts/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/platform-administrator")]
    [InlineData("POST", "/api/platform/accounts/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/platform-administrator/revocation")]
    [InlineData("POST", "/api/platform/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/suspension")]
    [InlineData("DELETE", "/api/platform/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/suspension")]
    [InlineData("POST", "/api/platform/organizations")]
    [InlineData("DELETE", "/api/platform/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/invitation")]
    public async Task EveryStateChangingPlatformRouteRejectsARequestWithoutTheAntiforgeryToken(string method, string path)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true)).ConfigureAwait(true);
        using HttpRequestMessage request = new(new HttpMethod(method), new Uri(path, UriKind.Relative)) { Content = JsonContent.Create(new { }) };

        using HttpResponseMessage response = await session.SendAsync(request).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Theory]
    [InlineData("PUT", "/api/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/members/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a11/role")]
    [InlineData("POST", "/api/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/members/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a11/block")]
    [InlineData("DELETE", "/api/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/members/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a11/block")]
    [InlineData("DELETE", "/api/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/members/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a11")]
    [InlineData("POST", "/api/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/invitations")]
    [InlineData("POST", "/api/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/invitations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a12/resend")]
    [InlineData("PUT", "/api/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/invitations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a12")]
    [InlineData("DELETE", "/api/organizations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a10/invitations/6f1c2f8e-8f0b-4a53-9d3a-3f7c2d1b9a12")]
    [InlineData("POST", "/api/invitations/current/membership")]
    public async Task EveryStateChangingRouteOfTheMembersFeatureRejectsARequestWithoutTheAntiforgeryToken(string method, string path)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true)).ConfigureAwait(true);
        using HttpRequestMessage request = new(new HttpMethod(method), new Uri(path, UriKind.Relative)) { Content = JsonContent.Create(new { }) };

        using HttpResponseMessage response = await session.SendAsync(request).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Theory]
    [InlineData("PUT", "/api/account/name")]
    [InlineData("PUT", "/api/account/photo")]
    [InlineData("DELETE", "/api/account/photo")]
    [InlineData("PUT", "/api/account/language")]
    [InlineData("PUT", "/api/account/appearance")]
    [InlineData("POST", "/api/account/email-change")]
    [InlineData("POST", "/api/account/email-change/resend")]
    [InlineData("DELETE", "/api/account/email-change")]
    [InlineData("POST", "/api/account/email-change/confirmation")]
    [InlineData("DELETE", "/api/account")]
    public async Task EveryStateChangingRouteOfTheProfileAndAccountFeatureRejectsARequestWithoutTheAntiforgeryToken(string method, string path)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        Guid accountId = await PlatformScope.CreateAccountAsync(api.Services).ConfigureAwait(true);
        using ApiSession session = await SessionSeed.SignedInAsync(api, await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(true)).ConfigureAwait(true);
        using HttpContent content = string.Equals(path, "/api/account/photo", StringComparison.Ordinal) && string.Equals(method, "PUT", StringComparison.Ordinal) ? new ByteArrayContent(LogoRequests.Png()) { Headers = { ContentType = new("image/png") } } : JsonContent.Create(new { });
        using HttpRequestMessage request = new(new HttpMethod(method), new Uri(path, UriKind.Relative)) { Content = content };

        using HttpResponseMessage response = await session.SendAsync(request).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task ValidHeaderPassesTheFilterAndReachesTheEndpoint()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync("/api/invitations/exchange", new { token = "unknown-token" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
    }
}