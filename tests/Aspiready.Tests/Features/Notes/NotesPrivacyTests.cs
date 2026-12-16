using System.Net;
using System.Text.Json;

using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Notes;

[Trait("Category", "Integration")]
public sealed class NotesPrivacyTests : IAsyncLifetime
{
    private const string TitleMarker = "Zq1TitleMarker";

    private const string BodyMarker = "Zq1BodyMarker";

    private const string SearchMarker = "Zq1SearchMarker";

    private const string AuthorName = "Maria Privateauthor";

    private const string AuthorEmail = "privateauthor@example.test";

    private const string AdministratorName = "Ana Administrator";

    private const string AdministratorEmail = "administrator@example.test";

    private const string OrganizationName = "Acme";

    private const string IncomingEnvelopeBodiesSql = "SELECT coalesce(string_agg(encode(body, 'escape'), ' '), '') FROM wolverine.wolverine_incoming_envelopes";

    private const string ActivitiesSql = "SELECT coalesce(string_agg(to_jsonb(\"OrganizationActivities\")::text, ' '), '') FROM \"OrganizationActivities\"";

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
    public async Task WritingSearchingAndDeletingNotesLeavesNoNoteTextSearchTermOrPersonalDataInLogsTracesActivitiesAuditOrOutboxPayloads()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using TraceCapture traces = new();
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount author = await scenario.SignInAsync(AuthorEmail, name: AuthorName).ConfigureAwait(true);

        Guid noteId = await NoteScenario.CreateNoteAsync(author.Session, scenario.OrganizationId, $"{TitleMarker} {SearchMarker}", $"{BodyMarker} first").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(author.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        using HttpResponseMessage edited = await NoteScenario.EditAsync(author.Session, scenario.OrganizationId, noteId, $"{TitleMarker} {SearchMarker} edited", $"{BodyMarker} second", version).ConfigureAwait(true);
        using HttpResponseMessage searched = await NoteScenario.ListAsync(author.Session, scenario.OrganizationId, $"?search={SearchMarker}&page=1").ConfigureAwait(true);
        using HttpResponseMessage read = await NoteScenario.GetAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);
        using HttpResponseMessage deleted = await NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(HttpStatusCode.OK, searched.StatusCode);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using JsonDocument found = await NoteScenario.ReadAsync(searched).ConfigureAwait(true);
        Assert.Equal(1, found.RootElement.GetProperty("total").GetInt32());

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the author is told about the deletion").ConfigureAwait(true);
        await Eventually.HoldsAsync(async () => await NoteScenario.HandledIncomingEnvelopesAsync(fixture, scenario.OrganizationId).ConfigureAwait(false) == 1, "the notice is handled").ConfigureAwait(true);

        string[] personal = [TitleMarker, BodyMarker, SearchMarker, AuthorName, AuthorEmail, AdministratorName, AdministratorEmail, OrganizationName];
        string organization = NoteScenario.ConnectionString(fixture, scenario.OrganizationId);

        AssertNoneIn([.. fixture.Logs.Messages], personal);
        AssertNoneIn(traces.Values, personal);
        AssertNoneIn([await Sql.ScalarAsync<string>(organization, ActivitiesSql, cancellationToken).ConfigureAwait(true)], personal);
        AssertNoneIn([await Sql.ScalarAsync<string>(organization, IncomingEnvelopeBodiesSql, cancellationToken).ConfigureAwait(true)], personal);
        AssertNoneIn([await Sql.ScalarAsync<string>(fixture.PlatformConnectionString, IncomingEnvelopeBodiesSql, cancellationToken).ConfigureAwait(true)], personal);
        AssertNoneIn(await AuditTextAsync(fixture, cancellationToken).ConfigureAwait(true), personal);
        Assert.NotEmpty(traces.Values);
    }

    private static async Task<string[]> AuditTextAsync(IntegrationFixture fixture, CancellationToken cancellationToken)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            List<Core.Features.Audit.AuditEntry> entries = await platform.AuditEntries.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(false);

            return [.. entries.Select(entry => JsonSerializer.Serialize(entry))];
        }
    }

    private static void AssertNoneIn(IReadOnlyCollection<string> haystack, string[] needles)
    {
        foreach (string needle in needles)
        {
            Assert.DoesNotContain(haystack, text => text.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }
    }
}