using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Notes.Reading.ListNotes;

[Trait("Category", "Integration")]
public sealed class ListNotesTests : IAsyncLifetime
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
    public async Task AnEmptyOrganizationListsNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        Assert.Empty(body.RootElement.GetProperty("items").EnumerateArray());
        Assert.Equal(1, body.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(20, body.RootElement.GetProperty("pageSize").GetInt32());
        Assert.Equal(0, body.RootElement.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task NotesAreListedMostRecentlyEditedFirstWithAuthorAndExcerpt()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("maria@example.test", name: "Maria Member").ConfigureAwait(true);
        string longBody = "first line\n\n  second   line " + new string('x', 200);

        _ = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Oldest").ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        _ = await NoteScenario.CreateNoteAsync(member.Session, scenario.OrganizationId, "Middle", longBody).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        _ = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Newest", "short").ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.ListAsync(member.Session, scenario.OrganizationId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        JsonElement[] items = [.. body.RootElement.GetProperty("items").EnumerateArray()];
        Assert.Equal(["Newest", "Middle", "Oldest"], [.. items.Select(item => item.GetProperty("title").GetString())]);
        Assert.Equal(3, body.RootElement.GetProperty("total").GetInt32());
        Assert.Equal("short", items[0].GetProperty("excerpt").GetString());
        Assert.Equal("Ana Administrator", items[0].GetProperty("author").GetProperty("name").GetString());
        Assert.Equal("Maria Member", items[1].GetProperty("author").GetProperty("name").GetString());
        string excerpt = items[1].GetProperty("excerpt").GetString()!;
        Assert.StartsWith("first line second line xxx", excerpt, StringComparison.Ordinal);
        Assert.EndsWith("…", excerpt, StringComparison.Ordinal);
        Assert.Equal(161, excerpt.Length);
        Assert.False(items[1].TryGetProperty("body", out _));
    }

    [Fact]
    public async Task NotesEditedAtTheSameInstantAreOrderedByIdDescending()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        DateTimeOffset instant = fixture.Time.GetStorableUtcNow();

        Guid first = await NoteScenario.InsertAsync(fixture, scenario.OrganizationId, scenario.Administrator.AccountId, "A", string.Empty, instant).ConfigureAwait(true);
        Guid second = await NoteScenario.InsertAsync(fixture, scenario.OrganizationId, scenario.Administrator.AccountId, "B", string.Empty, instant).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId).ConfigureAwait(true);

        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        Guid[] ids = [.. body.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("noteId").GetGuid())];
        Assert.Equal([.. new[] { first, second }.OrderByDescending(id => id)], ids);
    }

    [Fact]
    public async Task ThePagesHoldTwentyNotesAndAPageBeyondTheLastReturnsTheLast()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        DateTimeOffset start = fixture.Time.GetStorableUtcNow();

        for (int index = 0; index < 25; index++)
        {
            _ = await NoteScenario.InsertAsync(fixture, scenario.OrganizationId, scenario.Administrator.AccountId, $"Note {index:D2}", string.Empty, start.AddMinutes(index)).ConfigureAwait(true);
        }

        using HttpResponseMessage firstPage = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId).ConfigureAwait(true);
        using HttpResponseMessage lastPage = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId, "?page=2").ConfigureAwait(true);
        using HttpResponseMessage beyond = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId, "?page=99").ConfigureAwait(true);
        using HttpResponseMessage below = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId, "?page=-4").ConfigureAwait(true);

        using JsonDocument first = await NoteScenario.ReadAsync(firstPage).ConfigureAwait(true);
        using JsonDocument last = await NoteScenario.ReadAsync(lastPage).ConfigureAwait(true);
        using JsonDocument clamped = await NoteScenario.ReadAsync(beyond).ConfigureAwait(true);
        using JsonDocument floored = await NoteScenario.ReadAsync(below).ConfigureAwait(true);
        Assert.Equal(20, first.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(25, first.RootElement.GetProperty("total").GetInt32());
        Assert.Equal("Note 24", first.RootElement.GetProperty("items")[0].GetProperty("title").GetString());
        Assert.Equal(5, last.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal("Note 04", last.RootElement.GetProperty("items")[0].GetProperty("title").GetString());
        Assert.Equal(2, clamped.RootElement.GetProperty("page").GetInt32());
        Assert.Equal(5, clamped.RootElement.GetProperty("items").GetArrayLength());
        Assert.Equal(1, floored.RootElement.GetProperty("page").GetInt32());
    }

    [Fact]
    public async Task SearchMatchesTheTitleIgnoringCaseAndTreatsWildcardsAsLiterals()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        foreach (string title in new[] { "Quarterly PLAN", "Plan B", "100% done", "snake_case", "snakeXcase", "Other" })
        {
            fixture.Time.Advance(TimeSpan.FromSeconds(1));
            _ = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, title, "plan in the body only").ConfigureAwait(true);
        }

        Assert.Equal(["Plan B", "Quarterly PLAN"], await TitlesAsync(scenario, "?search=plan").ConfigureAwait(true));
        Assert.Equal(["Plan B", "Quarterly PLAN"], await TitlesAsync(scenario, "?search=%20%20PlAn%20").ConfigureAwait(true));
        Assert.Equal(["100% done"], await TitlesAsync(scenario, "?search=%25").ConfigureAwait(true));
        Assert.Equal(["snake_case"], await TitlesAsync(scenario, "?search=e_c").ConfigureAwait(true));
        Assert.Empty(await TitlesAsync(scenario, "?search=nothing").ConfigureAwait(true));
        Assert.Equal(6, (await TitlesAsync(scenario, "?search=").ConfigureAwait(true)).Length);
    }

    [Fact]
    public async Task ASearchOfTheLimitIsAcceptedAndALongerOneIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage accepted = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId, $"?search={new string('s', 120)}").ConfigureAwait(true);
        using HttpResponseMessage refused = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId, $"?search={new string('s', 121)}").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(refused, HttpStatusCode.BadRequest, "note.search.tooLong").ConfigureAwait(true);
        Assert.Equal("note.search.tooLong", Assert.Single(problem.RootElement.GetProperty("errors").GetProperty("search").EnumerateArray()).GetString());
    }

    [Fact]
    public async Task AnAuthorWhoLeftIsLabeledFormerWithoutNameOrId()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount leaver = await scenario.SignInAsync("leaver@example.test", name: "Leo Leaver").ConfigureAwait(true);
        _ = await NoteScenario.CreateNoteAsync(leaver.Session, scenario.OrganizationId, "Left behind").ConfigureAwait(true);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"Memberships\" SET \"Status\" = 'Removed' WHERE \"AccountId\" = '{leaver.AccountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId).ConfigureAwait(true);

        string text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(text);
        JsonElement author = body.RootElement.GetProperty("items")[0].GetProperty("author");
        Assert.Equal("former", author.GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, author.GetProperty("name").ValueKind);
        Assert.DoesNotContain("Leo Leaver", text, StringComparison.Ordinal);
        Assert.DoesNotContain(leaver.AccountId.ToString(), text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task EveryKindOfNonMemberIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
        using SeededAccount blocked = await scenario.SignInAsync("blocked@example.test", MembershipRole.Administrator, MembershipStatus.Blocked).ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);

        using HttpResponseMessage outsiderResponse = await NoteScenario.ListAsync(outsider.Session, scenario.OrganizationId).ConfigureAwait(true);
        using HttpResponseMessage blockedResponse = await NoteScenario.ListAsync(blocked.Session, scenario.OrganizationId).ConfigureAwait(true);
        using HttpResponseMessage anonymousResponse = await NoteScenario.ListAsync(anonymous, scenario.OrganizationId).ConfigureAwait(true);

        using JsonDocument outsiderProblem = await ProblemAssert.HoldsAsync(outsiderResponse, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument blockedProblem = await ProblemAssert.HoldsAsync(blockedResponse, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymousResponse.StatusCode);
    }

    private static async Task<string[]> TitlesAsync(MemberScenario scenario, string query)
    {
        using HttpResponseMessage response = await NoteScenario.ListAsync(scenario.Administrator.Session, scenario.OrganizationId, query).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(false);

        return [.. body.RootElement.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("title").GetString()!)];
    }
}