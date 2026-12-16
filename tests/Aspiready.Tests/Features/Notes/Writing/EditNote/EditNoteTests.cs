using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Notes;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Notes.Writing.EditNote;

[Trait("Category", "Integration")]
public sealed class EditNoteTests : IAsyncLifetime
{
    private const string FailingTriggerSql = """
        CREATE FUNCTION fail_activity() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'injected failure'; END $$;
        CREATE TRIGGER fail_activity BEFORE INSERT ON "OrganizationActivities" FOR EACH ROW EXECUTE FUNCTION fail_activity();
        """;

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
    public async Task TheAuthorEditsTheNoteAndAnEditedEntryIsRecordedInTheSameTransaction()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test", name: "Maria Member").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Draft", "first").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(author.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage response = await NoteScenario.EditAsync(author.Session, scenario.OrganizationId, noteId, "  Final  ", "second\r\nline  ", version).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        JsonElement note = body.RootElement;
        Assert.Equal("Final", note.GetProperty("title").GetString());
        Assert.Equal("second\nline", note.GetProperty("body").GetString());
        Assert.NotEqual(version, note.GetProperty("version").GetUInt32());
        Assert.True(note.GetProperty("editedAt").GetDateTimeOffset() > note.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(fixture.Time.GetStorableUtcNow(), note.GetProperty("editedAt").GetDateTimeOffset());
        Assert.True(note.GetProperty("canEdit").GetBoolean());
        Assert.Equal(2, note.GetProperty("historyTotal").GetInt32());
        Assert.Equal(["edited", "created"], [.. note.GetProperty("history").EnumerateArray().Select(entry => entry.GetProperty("action").GetString())]);
        Assert.Equal("Maria Member", note.GetProperty("history")[0].GetProperty("actor").GetProperty("name").GetString());
        Assert.Equal("Final", await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId, NoteActivityActions.Edited).ConfigureAwait(true));
        Assert.Equal(2, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await NoteScenario.OutgoingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnEditThatChangesNothingReturnsTheNoteWithoutANewVersionOrEntry()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Same", "text").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(5));

        using HttpResponseMessage response = await NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId, " Same ", "text\r\n", version).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        Assert.Equal(version, body.RootElement.GetProperty("version").GetUInt32());
        Assert.Equal(body.RootElement.GetProperty("createdAt").GetDateTimeOffset(), body.RootElement.GetProperty("editedAt").GetDateTimeOffset());
        Assert.Equal(1, body.RootElement.GetProperty("historyTotal").GetInt32());
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task OnlyTheAuthorCanEditEvenAnAdministratorIsRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test").ConfigureAwait(true);
        using SeededAccount other = await scenario.SignInAsync("rui@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Mine").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(author.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        using HttpResponseMessage member = await NoteScenario.EditAsync(other.Session, scenario.OrganizationId, noteId, "Taken", "x", version).ConfigureAwait(true);
        using HttpResponseMessage stale = await NoteScenario.EditAsync(other.Session, scenario.OrganizationId, noteId, "Taken", "x", version + 1).ConfigureAwait(true);
        using HttpResponseMessage administrator = await NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId, "Taken", "x", version).ConfigureAwait(true);

        using JsonDocument memberProblem = await ProblemAssert.HoldsAsync(member, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument staleProblem = await ProblemAssert.HoldsAsync(stale, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        using JsonDocument administratorProblem = await ProblemAssert.HoldsAsync(administrator, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        Assert.Equal("Mine", await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData("stale")]
    [InlineData("missing")]
    [InlineData("garbage")]
    public async Task AStaleMissingOrUnreadableVersionAnswers412AndChangesNothing(string kind)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Original", "text").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        using HttpResponseMessage response = await SendAsync(scenario, noteId, version, kind).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "note.versionMismatch").ConfigureAwait(true);
        Assert.Equal("Original", await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal(version, await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnUnknownNoteIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, Guid.NewGuid(), "Title", "x", version: 1).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
        await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
    }

    [Theory]
    [InlineData("", "ok", "title", "note.title.required")]
    [InlineData("TITLE_TOO_LONG", "ok", "title", "note.title.tooLong")]
    [InlineData("bell\u0007", "ok", "title", "note.title.invalid")]
    [InlineData("Title", "BODY_TOO_LONG", "body", "note.body.tooLong")]
    [InlineData("Title", "nul\u0000", "body", "note.body.invalid")]
    public async Task InvalidFieldsAnswer400WithTheCodeAndChangeNothing(string title, string body, string field, string code)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Original").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);
        string sentTitle = string.Equals(title, "TITLE_TOO_LONG", StringComparison.Ordinal) ? new string('t', 121) : title;
        string sentBody = string.Equals(body, "BODY_TOO_LONG", StringComparison.Ordinal) ? new string('b', 4001) : body;

        using HttpResponseMessage response = await NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId, sentTitle, sentBody, version).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, code).ConfigureAwait(true);
        Assert.Equal(code, Assert.Single(problem.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray()).GetString());
        Assert.Equal("Original", await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Theory]
    [InlineData("Removed")]
    [InlineData("Blocked")]
    public async Task AnAuthorWhoLeftTheOrganizationIsRefusedAtTheGate(string status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("leaver@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Left behind").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(author.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"Memberships\" SET \"Status\" = '{status}' WHERE \"AccountId\" = '{author.AccountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.EditAsync(author.Session, scenario.OrganizationId, noteId, "Changed", "x", version).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal("Left behind", await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AFailureAfterTheNoteWasUpdatedRollsBackTheEditAndItsEntry()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Original").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);
        await Sql.ExecuteAsync(NoteScenario.ConnectionString(fixture, scenario.OrganizationId), FailingTriggerSql, cancellationToken).ConfigureAwait(true);

        using HttpResponseMessage failed = await NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId, "Doomed", "x", version).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal("Original", await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal(version, await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await NoteScenario.OutgoingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousCallerGets401AndWithoutAntiforgeryGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Original").ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);

        using HttpResponseMessage unauthorized = await NoteScenario.EditAsync(anonymous, scenario.OrganizationId, noteId, "Changed", "x", version: 1).ConfigureAwait(true);
        using HttpResponseMessage forged = await scenario.Administrator.Session.RequestAsync(HttpMethod.Put, NoteScenario.NotePath(scenario.OrganizationId, noteId), new { title = "Changed", body = "x" }, withAntiforgery: false, ifMatch: "1").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(forged, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal("Original", await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true));
    }

    private static async Task<HttpResponseMessage> SendAsync(MemberScenario scenario, Guid noteId, uint version, string kind)
    {
        ApiSession session = scenario.Administrator.Session;

        return kind switch
        {
            "stale" => await NoteScenario.EditAsync(session, scenario.OrganizationId, noteId, "Changed", "x", version + 1).ConfigureAwait(false),
            "missing" => await NoteScenario.EditAsync(session, scenario.OrganizationId, noteId, "Changed", "x", version: null).ConfigureAwait(false),
            _ => await session.RequestAsync(HttpMethod.Put, NoteScenario.NotePath(scenario.OrganizationId, noteId), new { title = "Changed", body = "x" }, ifMatch: "\"abc\"").ConfigureAwait(false),
        };
    }
}