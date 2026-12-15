using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Accounts;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Accounts.ListPlatformAccounts;

[Trait("Category", "Integration")]
public sealed class ListPlatformAccountsTests : IAsyncLifetime
{
    private const string Path = "/api/platform/accounts";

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
    public async Task ListsByNameThenIdWithCreatedAndLastAccessAndNullWhenNeverAccessed()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        DateTimeOffset created = new(2026, 11, 3, 8, 0, 0, TimeSpan.Zero);
        DateTimeOffset lastAccess = new(2026, 12, 8, 9, 12, 0, TimeSpan.Zero);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "list-admin@example.test", name: "Zed Administrator").ConfigureAwait(true);
        Guid ana = await PlatformAccountSeed.AddAsync(fixture, api, "ana@example.test", "Ana Beatriz", createdAt: created, lastAccessAt: lastAccess).ConfigureAwait(true);
        Guid carlos = await PlatformAccountSeed.AddAsync(fixture, api, "carlos@example.test", "Carlos Silva", AccountStatus.Blocked, created).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync(Path).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        using JsonDocument body = await ReadAsync(response).ConfigureAwait(true);
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];

        Assert.Equal([ana, carlos, administrator.AccountId], items.Select(item => item.GetProperty("accountId").GetGuid()));
        Assert.Equal(["active", "blocked", "active"], items.Select(item => item.GetProperty("status").GetString()), StringComparer.Ordinal);
        Assert.Equal(created, items[0].GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(lastAccess, items[0].GetProperty("lastAccessAt").GetDateTimeOffset());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("lastAccessAt").ValueKind);
        Assert.Equal("ana@example.test", items[0].GetProperty("email").GetString());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(3, body.RootElement.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task SearchMatchesNameOrEmailByCaseInsensitiveContains()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "search-admin@example.test", name: "Zed Administrator").ConfigureAwait(true);
        Guid beatriz = await PlatformAccountSeed.AddAsync(fixture, api, "bia@example.test", "Ana Beatriz").ConfigureAwait(true);
        Guid byEmail = await PlatformAccountSeed.AddAsync(fixture, api, "someone.ANA@example.test", "Carlos Silva").ConfigureAwait(true);
        _ = await PlatformAccountSeed.AddAsync(fixture, api, "other@example.test", "Pedro Souza").ConfigureAwait(true);

        Guid[] byName = await SearchAsync(administrator, "BEATR").ConfigureAwait(true);
        Guid[] both = await SearchAsync(administrator, "ana").ConfigureAwait(true);

        Assert.Equal([beatriz], byName);
        Assert.Equal([beatriz, byEmail], both);
    }

    [Theory]
    [InlineData("50%", "Fifty 50% Off", "Fifty 5000 Off")]
    [InlineData("a_b", "Under a_b Score", "Under axb Score")]
    [InlineData(@"c\d", @"Back c\d Slash", "Back cd Slash")]
    public async Task WildcardsInTheSearchMatchLiterally(string term, string literalName, string lookalikeName)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "wildcard-admin@example.test", name: "Zed Administrator").ConfigureAwait(true);
        Guid literal = await PlatformAccountSeed.AddAsync(fixture, api, "literal@example.test", literalName).ConfigureAwait(true);
        _ = await PlatformAccountSeed.AddAsync(fixture, api, "lookalike@example.test", lookalikeName).ConfigureAwait(true);

        Guid[] found = await SearchAsync(administrator, term).ConfigureAwait(true);

        Assert.Equal([literal], found);
    }

    [Fact]
    public async Task TheStatusFilterKeepsActiveOrBlockedAccountsAndAnUnknownOrDeletedStatusIsRejected()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "status-admin@example.test", name: "Zed Administrator").ConfigureAwait(true);
        Guid active = await PlatformAccountSeed.AddAsync(fixture, api, "active@example.test", "Active Person").ConfigureAwait(true);
        Guid blocked = await PlatformAccountSeed.AddAsync(fixture, api, "blocked@example.test", "Blocked Person", AccountStatus.Blocked).ConfigureAwait(true);

        using HttpResponseMessage onlyActive = await administrator.Session.GetAsync($"{Path}?status=active").ConfigureAwait(true);
        using HttpResponseMessage onlyBlocked = await administrator.Session.GetAsync($"{Path}?status=blocked").ConfigureAwait(true);
        using HttpResponseMessage all = await administrator.Session.GetAsync($"{Path}?status=all").ConfigureAwait(true);
        using HttpResponseMessage unknown = await administrator.Session.GetAsync($"{Path}?status=banana").ConfigureAwait(true);
        using HttpResponseMessage deleted = await administrator.Session.GetAsync($"{Path}?status=deleted").ConfigureAwait(true);

        Assert.Equal([active, administrator.AccountId], await IdsAsync(onlyActive).ConfigureAwait(true));
        Assert.Equal([blocked], await IdsAsync(onlyBlocked).ConfigureAwait(true));
        Assert.Equal(3, (await IdsAsync(all).ConfigureAwait(true)).Length);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(unknown, HttpStatusCode.BadRequest, "validation.failed").ConfigureAwait(true);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("status", out _));
        using JsonDocument deletedProblem = await ProblemAssert.HoldsAsync(deleted, HttpStatusCode.BadRequest, "validation.failed").ConfigureAwait(true);
        Assert.True(deletedProblem.RootElement.GetProperty("errors").TryGetProperty("status", out _));
    }

    [Fact]
    public async Task AnOversizedSearchIsRejectedOnTheSearchFieldAndTheLimitItselfIsAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "long-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage atLimit = await administrator.Session.GetAsync($"{Path}?search={new string('a', 100)}").ConfigureAwait(true);
        using HttpResponseMessage tooLong = await administrator.Session.GetAsync($"{Path}?search={new string('a', 101)}").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, atLimit.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(tooLong, HttpStatusCode.BadRequest, "platform.search.tooLong").ConfigureAwait(true);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("search", out _));
    }

    [Fact]
    public async Task PagesHoldTwentyAccountsAndAPageBeyondTheLastIsClampedToTheLast()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "paging-admin@example.test", name: "Aaa Administrator").ConfigureAwait(true);

        for (int index = 0; index < 20; index++)
        {
            _ = await PlatformAccountSeed.AddAsync(fixture, api, $"paged{index:D2}@example.test", $"Paged {index:D2}").ConfigureAwait(true);
        }

        using HttpResponseMessage first = await administrator.Session.GetAsync(Path).ConfigureAwait(true);
        using HttpResponseMessage beyond = await administrator.Session.GetAsync($"{Path}?page=9").ConfigureAwait(true);
        using HttpResponseMessage zero = await administrator.Session.GetAsync($"{Path}?page=0").ConfigureAwait(true);

        using JsonDocument firstPage = await ReadAsync(first).ConfigureAwait(true);
        using JsonDocument lastPage = await ReadAsync(beyond).ConfigureAwait(true);
        using JsonDocument zeroPage = await ReadAsync(zero).ConfigureAwait(true);

        Assert.Equal(20, firstPage.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(21, firstPage.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(2, lastPage.RootElement.GetProperty("page").GetInt32());
        Assert.Equal("Paged 19", Assert.Single(lastPage.RootElement.GetProperty("items").EnumerateArray()).GetProperty("name").GetString());
        Assert.Equal(1, zeroPage.RootElement.GetProperty("page").GetInt32());
    }

    [Fact]
    public async Task NoMatchesAnswersAnEmptyFirstPage()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "empty-admin@example.test").ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync($"{Path}?search=nobody-matches&page=4").ConfigureAwait(true);

        using JsonDocument body = await ReadAsync(response).ConfigureAwait(true);
        Assert.Equal(0, body.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(0, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
    }

    [Fact]
    public async Task OnlyAnActivePlatformAdministratorCanList()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount member = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "plain-member@example.test", platformAdministrator: false).ConfigureAwait(true);
        using ApiSession anonymous = new(api);

        using HttpResponseMessage forbidden = await member.Session.GetAsync(Path).ConfigureAwait(true);
        using HttpResponseMessage unauthenticated = await anonymous.GetAsync(Path).ConfigureAwait(true);

        using JsonDocument forbiddenProblem = await ProblemAssert.HoldsAsync(forbidden, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument unauthenticatedProblem = await ProblemAssert.HoldsAsync(unauthenticated, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
    }

    private static async Task<Guid[]> SearchAsync(SeededAccount administrator, string term)
    {
        using HttpResponseMessage response = await administrator.Session.GetAsync($"{Path}?search={Uri.EscapeDataString(term)}").ConfigureAwait(false);

        return await IdsAsync(response).ConfigureAwait(false);
    }

    private static async Task<Guid[]> IdsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await ReadAsync(response).ConfigureAwait(false);

        return [.. body.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("accountId").GetGuid())];
    }

    private static async Task<JsonDocument> ReadAsync(HttpResponseMessage response)
    {
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
    }

    [Fact]
    public async Task EachAccountCarriesThePhotoVersionOrNull()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "photo-list-admin@example.test", name: "Zed Administrator").ConfigureAwait(true);
        Guid ana = await PlatformAccountSeed.AddAsync(fixture, api, "photo-list-ana@example.test", "Ana Beatriz").ConfigureAwait(true);
        Guid photo = await AccountPhotoSeed.SetAsync(fixture, ana).ConfigureAwait(true);

        using HttpResponseMessage response = await administrator.Session.GetAsync(Path).ConfigureAwait(true);
        using JsonDocument body = await ReadAsync(response).ConfigureAwait(true);

        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal(photo, items[0].GetProperty("photoVersion").GetGuid());
        Assert.Equal(JsonValueKind.Null, items[1].GetProperty("photoVersion").ValueKind);
    }

    [Fact]
    public async Task ATombstoneNeverAppearsUnderAnyFilterOrSearch()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "tombstone-admin@example.test", name: "Zed Administrator").ConfigureAwait(true);
        Guid active = await PlatformAccountSeed.AddAsync(fixture, api, "alive@example.test", "Alive Person").ConfigureAwait(true);
        Guid tombstone = await EmailChangeFlow.AddTombstoneAsync(fixture).ConfigureAwait(true);

        using HttpResponseMessage all = await administrator.Session.GetAsync(Path).ConfigureAwait(true);
        using HttpResponseMessage onlyActive = await administrator.Session.GetAsync($"{Path}?status=active").ConfigureAwait(true);
        using HttpResponseMessage onlyBlocked = await administrator.Session.GetAsync($"{Path}?status=blocked").ConfigureAwait(true);
        using HttpResponseMessage search = await administrator.Session.GetAsync($"{Path}?search=alive").ConfigureAwait(true);

        using JsonDocument allBody = await ReadAsync(all).ConfigureAwait(true);

        Assert.Equal([active, administrator.AccountId], await IdsAsync(all).ConfigureAwait(true));
        Assert.Equal(2, allBody.RootElement.GetProperty("total").GetInt32());
        Assert.DoesNotContain(tombstone, await IdsAsync(onlyActive).ConfigureAwait(true));
        Assert.DoesNotContain(tombstone, await IdsAsync(onlyBlocked).ConfigureAwait(true));
        Assert.Equal([active], await IdsAsync(search).ConfigureAwait(true));
    }
}