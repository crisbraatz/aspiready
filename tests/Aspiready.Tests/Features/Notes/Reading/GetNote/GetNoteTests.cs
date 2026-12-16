using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Notes;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Notes.Reading.GetNote;

[Trait("Category", "Integration")]
public sealed class GetNoteTests : IAsyncLifetime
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
    public async Task AMemberReadsANoteWithItsBodyAuthorVersionAndCreatedEntry()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test", name: "Maria Member").ConfigureAwait(true);
        using SeededAccount reader = await scenario.SignInAsync("rui@example.test", name: "Rui Reader").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Plan", "line one\nline two").ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.GetAsync(reader.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        JsonElement note = body.RootElement;
        Assert.Equal(noteId, note.GetProperty("noteId").GetGuid());
        Assert.Equal("Plan", note.GetProperty("title").GetString());
        Assert.Equal("line one\nline two", note.GetProperty("body").GetString());
        Assert.Equal("Maria Member", note.GetProperty("author").GetProperty("name").GetString());
        Assert.True(note.GetProperty("version").GetUInt32() > 0);
        Assert.False(note.GetProperty("canEdit").GetBoolean());
        Assert.False(note.GetProperty("canDelete").GetBoolean());
        Assert.Equal(1, note.GetProperty("historyTotal").GetInt32());
        JsonElement entry = Assert.Single(note.GetProperty("history").EnumerateArray());
        Assert.Equal("created", entry.GetProperty("action").GetString());
        Assert.Equal("Maria Member", entry.GetProperty("actor").GetProperty("name").GetString());
    }

    [Fact]
    public async Task OnlyTheAuthorCanEditAndTheAuthorOrAnAdministratorCanDelete()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test").ConfigureAwait(true);
        using SeededAccount other = await scenario.SignInAsync("rui@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Plan").ConfigureAwait(true);

        Assert.Equal((true, true), await PermissionsAsync(author, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal((false, false), await PermissionsAsync(other, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal((false, true), await PermissionsAsync(scenario.Administrator, scenario.OrganizationId, noteId).ConfigureAwait(true));
    }

    [Fact]
    public async Task TheHistoryHoldsTheTwentyMostRecentEntriesNewestFirstAndCountsAll()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount editor = await scenario.SignInAsync("maria@example.test", name: "Maria Member").ConfigureAwait(true);
        DateTimeOffset start = fixture.Time.GetStorableUtcNow();
        (Guid, string, DateTimeOffset)[] activities =
        [
            (scenario.Administrator.AccountId, NoteActivityActions.Created, start),
            .. Enumerable.Range(1, 24).Select(index => (editor.AccountId, NoteActivityActions.Edited, start.AddMinutes(index))),
        ];
        Guid noteId = await NoteScenario.InsertAsync(fixture, scenario.OrganizationId, scenario.Administrator.AccountId, "Busy", string.Empty, start.AddMinutes(24), activities).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.GetAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        JsonElement[] history = [.. body.RootElement.GetProperty("history").EnumerateArray()];
        Assert.Equal(25, body.RootElement.GetProperty("historyTotal").GetInt32());
        Assert.Equal(20, history.Length);
        Assert.Equal(start.AddMinutes(24), history[0].GetProperty("occurredAt").GetDateTimeOffset());
        Assert.Equal(start.AddMinutes(5), history[^1].GetProperty("occurredAt").GetDateTimeOffset());
        Assert.All(history, entry => Assert.Equal("edited", entry.GetProperty("action").GetString()));
        Assert.Equal("Maria Member", history[0].GetProperty("actor").GetProperty("name").GetString());
    }

    [Fact]
    public async Task TheCreatedAndEditedEntriesAreLabeledByWhoMadeThem()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount editor = await scenario.SignInAsync("maria@example.test", name: "Maria Member").ConfigureAwait(true);
        DateTimeOffset start = fixture.Time.GetStorableUtcNow();
        Guid noteId = await NoteScenario.InsertAsync(
            fixture,
            scenario.OrganizationId,
            scenario.Administrator.AccountId,
            "Shared",
            string.Empty,
            start.AddMinutes(1),
            (scenario.Administrator.AccountId, NoteActivityActions.Created, start),
            (editor.AccountId, NoteActivityActions.Edited, start.AddMinutes(1))).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.GetAsync(editor.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        JsonElement[] history = [.. body.RootElement.GetProperty("history").EnumerateArray()];
        Assert.Equal(["edited", "created"], [.. history.Select(entry => entry.GetProperty("action").GetString())]);
        Assert.Equal(["Maria Member", "Ana Administrator"], [.. history.Select(entry => entry.GetProperty("actor").GetProperty("name").GetString())]);
    }

    [Fact]
    public async Task AnAuthorWhoLeftIsFormerButAnAdministratorStillSeesTheNoteAndCanDeleteIt()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount leaver = await scenario.SignInAsync("leaver@example.test", name: "Leo Leaver").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(leaver.Session, scenario.OrganizationId, "Left behind").ConfigureAwait(true);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"Memberships\" SET \"Status\" = 'Blocked' WHERE \"AccountId\" = '{leaver.AccountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.GetAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);
        using HttpResponseMessage lost = await NoteScenario.GetAsync(leaver.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        string text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(text);
        Assert.Equal("former", body.RootElement.GetProperty("author").GetProperty("state").GetString());
        Assert.Equal("former", body.RootElement.GetProperty("history")[0].GetProperty("actor").GetProperty("state").GetString());
        Assert.True(body.RootElement.GetProperty("canDelete").GetBoolean());
        Assert.DoesNotContain("Leo Leaver", text, StringComparison.Ordinal);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(lost, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnUnknownNoteIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.GetAsync(scenario.Administrator.Session, scenario.OrganizationId, Guid.NewGuid()).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
    }

    private static async Task<(bool CanEdit, bool CanDelete)> PermissionsAsync(SeededAccount account, Guid organizationId, Guid noteId)
    {
        using HttpResponseMessage response = await NoteScenario.GetAsync(account.Session, organizationId, noteId).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(false);

        return (body.RootElement.GetProperty("canEdit").GetBoolean(), body.RootElement.GetProperty("canDelete").GetBoolean());
    }
}