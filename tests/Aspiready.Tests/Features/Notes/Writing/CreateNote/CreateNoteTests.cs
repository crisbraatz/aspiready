using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Notes.Writing.CreateNote;

[Trait("Category", "Integration")]
public sealed class CreateNoteTests : IAsyncLifetime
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
    public async Task AMemberCreatesANoteAndItsActivityInTheOrganizationDatabase()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount member = await scenario.SignInAsync("maria@example.test", name: "Maria Member").ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.CreateAsync(member.Session, scenario.OrganizationId, "  Quarterly plan  ", "Agenda\r\nfor the quarter  \n").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        JsonElement note = body.RootElement;
        Guid noteId = note.GetProperty("noteId").GetGuid();
        Assert.Equal($"/api/organizations/{scenario.OrganizationId}/notes/{noteId}", response.Headers.Location?.ToString());
        Assert.Equal("Quarterly plan", note.GetProperty("title").GetString());
        Assert.Equal("Agenda\nfor the quarter", note.GetProperty("body").GetString());
        Assert.Equal("active", note.GetProperty("author").GetProperty("state").GetString());
        Assert.Equal(member.AccountId, note.GetProperty("author").GetProperty("accountId").GetGuid());
        Assert.Equal("Maria Member", note.GetProperty("author").GetProperty("name").GetString());
        Assert.Equal(fixture.Time.GetStorableUtcNow(), note.GetProperty("createdAt").GetDateTimeOffset());
        Assert.Equal(note.GetProperty("createdAt").GetDateTimeOffset(), note.GetProperty("editedAt").GetDateTimeOffset());
        Assert.True(note.GetProperty("version").GetUInt32() > 0);
        Assert.True(note.GetProperty("canEdit").GetBoolean());
        Assert.True(note.GetProperty("canDelete").GetBoolean());
        Assert.Equal(1, note.GetProperty("historyTotal").GetInt32());
        JsonElement entry = Assert.Single(note.GetProperty("history").EnumerateArray());
        Assert.Equal("created", entry.GetProperty("action").GetString());
        Assert.Equal(member.AccountId, entry.GetProperty("actor").GetProperty("accountId").GetGuid());

        Assert.Equal(noteId, await Sql.ScalarAsync<Guid>(NoteScenario.ConnectionString(fixture, scenario.OrganizationId), "SELECT \"Id\" FROM \"Notes\"", cancellationToken).ConfigureAwait(true));
        Assert.Equal(member.AccountId, await Sql.ScalarAsync<Guid>(NoteScenario.ConnectionString(fixture, scenario.OrganizationId), "SELECT \"AuthorAccountId\" FROM \"Notes\"", cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(NoteActivityActions.Created, await Sql.ScalarAsync<string>(NoteScenario.ConnectionString(fixture, scenario.OrganizationId), "SELECT \"Action\" FROM \"OrganizationActivities\"", cancellationToken).ConfigureAwait(true));
        Assert.Equal(noteId, await Sql.ScalarAsync<Guid>(NoteScenario.ConnectionString(fixture, scenario.OrganizationId), "SELECT \"SubjectId\" FROM \"OrganizationActivities\"", cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await NoteScenario.OutgoingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
        Assert.False(await Sql.ScalarAsync<bool>(fixture.PlatformConnectionString, "SELECT to_regclass('public.\"Notes\"') IS NOT NULL", cancellationToken).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAdministratorCreatesANoteWithAnEmptyBody()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Only a title", string.Empty).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        Assert.Equal(string.Empty, body.RootElement.GetProperty("body").GetString());
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ABodyWithTabsAndLineBreaksIsKept()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Layout", "a\tb\n\n  c").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using JsonDocument body = await NoteScenario.ReadAsync(response).ConfigureAwait(true);
        Assert.Equal("a\tb\n\n  c", body.RootElement.GetProperty("body").GetString());
    }

    [Theory]
    [InlineData("", "ok", "title", "note.title.required")]
    [InlineData("   ", "ok", "title", "note.title.required")]
    [InlineData("TITLE_TOO_LONG", "ok", "title", "note.title.tooLong")]
    [InlineData("bell\u0007", "ok", "title", "note.title.invalid")]
    [InlineData("line\nbreak", "ok", "title", "note.title.invalid")]
    [InlineData("flip‮ed", "ok", "title", "note.title.invalid")]
    [InlineData("Title", "BODY_TOO_LONG", "body", "note.body.tooLong")]
    [InlineData("Title", "nul\u0000", "body", "note.body.invalid")]
    [InlineData("Title", "flip⁧ed", "body", "note.body.invalid")]
    public async Task InvalidFieldsAnswer400WithTheCodeAndWriteNothing(string title, string body, string field, string code)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        string sentTitle = string.Equals(title, "TITLE_TOO_LONG", StringComparison.Ordinal) ? new string('t', 121) : title;
        string sentBody = string.Equals(body, "BODY_TOO_LONG", StringComparison.Ordinal) ? new string('b', 4001) : body;

        using HttpResponseMessage response = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, sentTitle, sentBody).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, code).ConfigureAwait(true);
        Assert.Equal(code, Assert.Single(problem.RootElement.GetProperty("errors").GetProperty(field).EnumerateArray()).GetString());
        await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
    }

    [Fact]
    public async Task ATitleAndABodyAtTheLimitAreAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, new string('t', 120), new string('b', 4000)).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task AFailureAfterTheNoteWasInsertedRollsBackTheNoteAndTheActivity()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        string connectionString = NoteScenario.ConnectionString(fixture, scenario.OrganizationId);
        await Sql.ExecuteAsync(connectionString, FailingTriggerSql, cancellationToken).ConfigureAwait(true);

        using HttpResponseMessage failed = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Doomed", "never stored").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        await Sql.ExecuteAsync(connectionString, "DROP TRIGGER fail_activity ON \"OrganizationActivities\"", cancellationToken).ConfigureAwait(true);

        using HttpResponseMessage retried = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Fine", "stored").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, retried.StatusCode);
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousCallerGets401AndWithoutAntiforgeryGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);

        using HttpResponseMessage unauthorized = await NoteScenario.CreateAsync(anonymous, scenario.OrganizationId, "Title", "Body").ConfigureAwait(true);
        using HttpResponseMessage forged = await scenario.Administrator.Session.PostAsync(NoteScenario.NotesPath(scenario.OrganizationId), new { title = "Title", body = "Body" }, withAntiforgery: false).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(forged, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnOrganizationThatIsNotActiveIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.CreateAsync(scenario.Administrator.Session, scenario.OrganizationId, "Title", "Body").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
    }
}