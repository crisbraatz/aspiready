using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Profile.GetProfile;

[Trait("Category", "Integration")]
public sealed class GetProfileTests : IAsyncLifetime
{
    private const string Path = "/api/account/profile";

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
    public async Task TheProfileHoldsTheNameTheEmailTheDefaultsAndTheVersionAsETag()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "profile-read@example.test", platformAdministrator: false, name: "Ana Souza").ConfigureAwait(true);

        using HttpResponseMessage response = await account.Session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal("\"1\"", response.Headers.ETag?.Tag);
        Assert.Equal(account.AccountId, body.RootElement.GetProperty("accountId").GetGuid());
        Assert.Equal("Ana Souza", body.RootElement.GetProperty("name").GetString());
        Assert.Equal("profile-read@example.test", body.RootElement.GetProperty("email").GetString());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("photoVersion").ValueKind);
        Assert.Equal("en", body.RootElement.GetProperty("language").GetString());
        Assert.Equal("System", body.RootElement.GetProperty("appearance").GetString());
        Assert.Equal(1, body.RootElement.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task TheProfileReflectsStoredPreferencesPhotoAndVersion()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "profile-stored@example.test", platformAdministrator: false).ConfigureAwait(true);
        Guid photo = Guid.CreateVersion7();
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = await platform.Users
                .Where(candidate => candidate.Id == account.AccountId)
                .ExecuteUpdateAsync(
                    setters => setters
                        .SetProperty(candidate => candidate.Language, "pt-BR")
                        .SetProperty(candidate => candidate.Appearance, AccountAppearance.Dark)
                        .SetProperty(candidate => candidate.PhotoObjectId, photo)
                        .SetProperty(candidate => candidate.ProfileVersion, 7),
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(true);
        }

        using HttpResponseMessage response = await account.Session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal("\"7\"", response.Headers.ETag?.Tag);
        Assert.Equal("pt-BR", body.RootElement.GetProperty("language").GetString());
        Assert.Equal("Dark", body.RootElement.GetProperty("appearance").GetString());
        Assert.Equal(photo, body.RootElement.GetProperty("photoVersion").GetGuid());
        Assert.Equal(7, body.RootElement.GetProperty("version").GetInt32());
    }

    [Fact]
    public async Task AnAnonymousRequestGets401()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage response = await anonymous.GetAsync(Path).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }
}