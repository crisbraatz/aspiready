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

    [Fact]
    public async Task ValidHeaderPassesTheFilterAndReachesTheEndpoint()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync("/api/invitations/exchange", new { token = "unknown-token" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
    }
}