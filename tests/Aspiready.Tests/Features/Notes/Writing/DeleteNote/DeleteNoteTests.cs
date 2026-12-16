using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Notes.Writing.DeleteNote;

[Trait("Category", "Integration")]
public sealed class DeleteNoteTests : IAsyncLifetime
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
    public async Task TheAuthorDeletesTheNoteAndOnlyIdsStayInTheDeletedEntry()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Secret title", "secret body").ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.DeleteAsync(author.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(2, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId, NoteActivityActions.Deleted).ConfigureAwait(true));
        string connectionString = NoteScenario.ConnectionString(fixture, scenario.OrganizationId);
        Assert.Equal(author.AccountId, await Sql.ScalarAsync<Guid>(connectionString, $"SELECT \"ActorAccountId\" FROM \"OrganizationActivities\" WHERE \"Action\" = '{NoteActivityActions.Deleted}'", cancellationToken).ConfigureAwait(true));
        Assert.Equal(noteId, await Sql.ScalarAsync<Guid>(connectionString, $"SELECT \"SubjectId\" FROM \"OrganizationActivities\" WHERE \"Action\" = '{NoteActivityActions.Deleted}'", cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await Sql.ScalarAsync<long>(connectionString, "SELECT count(*) FROM \"OrganizationActivities\" WHERE to_jsonb(\"OrganizationActivities\")::text ILIKE '%secret%'", cancellationToken).ConfigureAwait(true));

        using HttpResponseMessage reread = await NoteScenario.GetAsync(author.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);
        using HttpResponseMessage again = await NoteScenario.DeleteAsync(author.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        using JsonDocument notFound = await ProblemAssert.HoldsAsync(reread, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
        using JsonDocument deleted = await ProblemAssert.HoldsAsync(again, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAdministratorDeletesANoteOfAnotherMember()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Someone else's").ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId, NoteActivityActions.Deleted).ConfigureAwait(true));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, TestContext.Current.CancellationToken).ConfigureAwait(true));

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the author is told about the deletion").ConfigureAwait(true);
    }

    [Fact]
    public async Task AMemberCannotDeleteANoteOfAnotherMember()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount other = await scenario.SignInAsync("rui@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Administrator's").ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.DeleteAsync(other.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnUnknownNoteIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, Guid.NewGuid()).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
        await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
    }

    [Theory]
    [InlineData("Removed")]
    [InlineData("Blocked")]
    public async Task AnAdministratorStillDeletesTheNoteOfAnAuthorWhoLeftButTheAuthorIsRefusedAtTheGate(string status)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("leaver@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Left behind").ConfigureAwait(true);

        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"Memberships\" SET \"Status\" = '{status}' WHERE \"AccountId\" = '{author.AccountId}'", TestContext.Current.CancellationToken).ConfigureAwait(true);

        using HttpResponseMessage refused = await NoteScenario.DeleteAsync(author.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);
        using HttpResponseMessage response = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(refused, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AFailureAfterTheNoteWasRemovedRollsBackTheDeletion()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Survivor").ConfigureAwait(true);
        await Sql.ExecuteAsync(NoteScenario.ConnectionString(fixture, scenario.OrganizationId), FailingTriggerSql, cancellationToken).ConfigureAwait(true);

        using HttpResponseMessage failed = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await NoteScenario.OutgoingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAnonymousCallerGets401AndWithoutAntiforgeryGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Kept").ConfigureAwait(true);
        using ApiSession anonymous = new(scenario.Api);

        using HttpResponseMessage unauthorized = await NoteScenario.DeleteAsync(anonymous, scenario.OrganizationId, noteId).ConfigureAwait(true);
        using HttpResponseMessage forged = await scenario.Administrator.Session.RequestAsync(HttpMethod.Delete, NoteScenario.NotePath(scenario.OrganizationId, noteId), withAntiforgery: false).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(forged, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnOrganizationThatIsNotActiveIsNotFound()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: OrganizationStatus.Suspended, provisioned: true).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, Guid.NewGuid()).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
    }
}