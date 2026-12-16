using System.Net;

using Aspiready.Core.Common.Email;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Notes;

[Trait("Category", "Integration")]
public sealed class NoteOutboxTests : IAsyncLifetime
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
    public async Task AnAdministratorDeletingAnotherMembersNoteSendsExactlyOneEmailAndTheOrganizationInboxRowEndsHandled()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test", name: "Maria Author").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Distinctive note title", "distinctive note body").ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the author is told about the deletion").ConfigureAwait(true);
        await Eventually.HoldsAsync(async () => await NoteScenario.HandledIncomingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(false) == 1, "the organization inbox row is handled").ConfigureAwait(true);

        EmailContent email = fixture.Emails.Delivered[0];

        Assert.Equal("maria@example.test", email.RecipientAddress);
        Assert.Equal("An administrator deleted a note you wrote", email.Subject);
        Assert.DoesNotContain("Distinctive", email.TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Distinctive", email.HtmlBody, StringComparison.Ordinal);
        Assert.DoesNotContain("Ana Administrator", email.TextBody, StringComparison.Ordinal);
        Assert.Equal(0, await NoteScenario.OutgoingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
        Assert.Equal(0, await PlatformData.IncomingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
        _ = Assert.Single(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task TheAuthorDeletingTheirOwnNoteSendsNothing()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Mine").ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(0, await NoteScenario.OutgoingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await NoteScenario.HandledIncomingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await PlatformData.OutgoingEnvelopesAsync(fixture, cancellationToken).ConfigureAwait(true));
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task ATransactionFailingAfterTheDeletionChangesNothingAndSendsNothing()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Survivor").ConfigureAwait(true);
        await Sql.ExecuteAsync(NoteScenario.ConnectionString(fixture, scenario.OrganizationId), FailingTriggerSql, cancellationToken).ConfigureAwait(true);

        using HttpResponseMessage failed = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await NoteScenario.OutgoingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(0, await NoteScenario.HandledIncomingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task ADeletedAuthorAccountGetsNoEmail()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync("maria@example.test").ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, "Orphan").ConfigureAwait(true);
        await Sql.ExecuteAsync(fixture.PlatformConnectionString, $"UPDATE \"AspNetUsers\" SET \"Status\" = 'Deleted' WHERE \"Id\" = '{author.AccountId}'", cancellationToken).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        await Eventually.HoldsAsync(async () => await NoteScenario.HandledIncomingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(false) == 1, "the organization inbox row is handled").ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
    }
}