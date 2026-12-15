using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Accounts.Email.CancelEmailChange;

[Trait("Category", "Integration")]
public sealed class CancelEmailChangeTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await EmailChangeFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task CancellingDeletesOnlyThePendingChangeOfTheSignedInAccount()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "cancel-self@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "cancel-other@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, "cancel-new@example.test", code: "042917").ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, other.AccountId, "other-new@example.test", code: "042917").ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.RequestAsync(HttpMethod.Delete, EmailChangeFlow.Path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(other.AccountId, Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).AccountId);
    }

    [Fact]
    public async Task CancellingWithNothingPendingStillAnswers204AndKeepsAConfirmedChangeForItsNotice()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount none = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "cancel-none@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount confirmed = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "cancel-confirmed@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, confirmed.AccountId, "confirmed-new@example.test", EmailChangeState.Confirmed).ConfigureAwait(true);

        using HttpResponseMessage first = await none.Session.RequestAsync(HttpMethod.Delete, EmailChangeFlow.Path).ConfigureAwait(true);
        using HttpResponseMessage second = await confirmed.Session.RequestAsync(HttpMethod.Delete, EmailChangeFlow.Path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.Equal(EmailChangeState.Confirmed, Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).State);
    }

    [Fact]
    public async Task AnAnonymousCancelGets401AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "cancel-csrf@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, "cancel-new@example.test").ConfigureAwait(true);

        using HttpResponseMessage unauthenticated = await anonymous.RequestAsync(HttpMethod.Delete, EmailChangeFlow.Path).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await account.Session.RequestAsync(HttpMethod.Delete, EmailChangeFlow.Path, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument unauthenticatedProblem = await ProblemAssert.HoldsAsync(unauthenticated, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument withoutTokenProblem = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        _ = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
    }
}