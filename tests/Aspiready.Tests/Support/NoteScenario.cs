using System.Text.Json;

using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Organizations.Activity;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;
using Aspiready.Tests.Infrastructure;

using Npgsql;

namespace Aspiready.Tests.Support;

internal static class NoteScenario
{
    private const string OutgoingEnvelopesTableSql = "SELECT to_regclass('wolverine.wolverine_outgoing_envelopes') IS NOT NULL";

    private const string OutgoingEnvelopesSql = "SELECT count(*) FROM wolverine.wolverine_outgoing_envelopes";

    private const string IncomingEnvelopesTableSql = "SELECT to_regclass('wolverine.wolverine_incoming_envelopes') IS NOT NULL";

    private const string HandledIncomingEnvelopesSql = "SELECT count(*) FROM wolverine.wolverine_incoming_envelopes WHERE status = 'Handled'";

    public static string NotesPath(Guid organizationId)
    {
        return $"/api/organizations/{organizationId}/notes";
    }

    public static string NotePath(Guid organizationId, Guid noteId)
    {
        return $"{NotesPath(organizationId)}/{noteId}";
    }

    public static string ConnectionString(IntegrationFixture fixture, Guid organizationId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        return new NpgsqlConnectionStringBuilder(fixture.ServerConnectionString) { Database = OrganizationDatabaseName.For(organizationId) }.ConnectionString;
    }

    public static async Task<long> NotesAsync(IntegrationFixture fixture, Guid organizationId)
    {
        return await Sql.ScalarAsync<long>(ConnectionString(fixture, organizationId), "SELECT count(*) FROM \"Notes\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<long> ActivitiesAsync(IntegrationFixture fixture, Guid organizationId)
    {
        return await Sql.ScalarAsync<long>(ConnectionString(fixture, organizationId), "SELECT count(*) FROM \"OrganizationActivities\"", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<long> OutgoingEnvelopesAsync(IntegrationFixture fixture, Guid organizationId)
    {
        string connectionString = ConnectionString(fixture, organizationId);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        return await Sql.ScalarAsync<bool>(connectionString, OutgoingEnvelopesTableSql, cancellationToken).ConfigureAwait(false)
            ? await Sql.ScalarAsync<long>(connectionString, OutgoingEnvelopesSql, cancellationToken).ConfigureAwait(false)
            : 0;
    }

    public static async Task<long> HandledIncomingEnvelopesAsync(IntegrationFixture fixture, Guid organizationId)
    {
        string connectionString = ConnectionString(fixture, organizationId);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;

        return await Sql.ScalarAsync<bool>(connectionString, IncomingEnvelopesTableSql, cancellationToken).ConfigureAwait(false)
            ? await Sql.ScalarAsync<long>(connectionString, HandledIncomingEnvelopesSql, cancellationToken).ConfigureAwait(false)
            : 0;
    }

    public static async Task AssertNothingWrittenAsync(IntegrationFixture fixture, Guid organizationId)
    {
        Assert.Equal(0, await NotesAsync(fixture, organizationId).ConfigureAwait(false));
        Assert.Equal(0, await ActivitiesAsync(fixture, organizationId).ConfigureAwait(false));
        Assert.Equal(0, await OutgoingEnvelopesAsync(fixture, organizationId).ConfigureAwait(false));
    }

    public static async Task<HttpResponseMessage> CreateAsync(ApiSession session, Guid organizationId, string title, string body)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.PostAsync(NotesPath(organizationId), new { title, body }).ConfigureAwait(false);
    }

    public static async Task<Guid> CreateNoteAsync(ApiSession session, Guid organizationId, string title, string body = "")
    {
        using HttpResponseMessage response = await CreateAsync(session, organizationId, title, body).ConfigureAwait(false);

        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);

        using JsonDocument note = await ReadAsync(response).ConfigureAwait(false);

        return note.RootElement.GetProperty("noteId").GetGuid();
    }

    public static async Task<HttpResponseMessage> ListAsync(ApiSession session, Guid organizationId, string query = "")
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.GetAsync($"{NotesPath(organizationId)}{query}").ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> GetAsync(ApiSession session, Guid organizationId, Guid noteId)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.GetAsync(NotePath(organizationId, noteId)).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> EditAsync(ApiSession session, Guid organizationId, Guid noteId, string title, string body, uint? version)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.RequestAsync(HttpMethod.Put, NotePath(organizationId, noteId), new { title, body }, ifMatch: version is null ? null : $"\"{version}\"").ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> DeleteAsync(ApiSession session, Guid organizationId, Guid noteId)
    {
        ArgumentNullException.ThrowIfNull(session);

        return await session.RequestAsync(HttpMethod.Delete, NotePath(organizationId, noteId)).ConfigureAwait(false);
    }

    public static async Task<uint> VersionAsync(ApiSession session, Guid organizationId, Guid noteId)
    {
        using HttpResponseMessage response = await GetAsync(session, organizationId, noteId).ConfigureAwait(false);

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);

        using JsonDocument note = await ReadAsync(response).ConfigureAwait(false);

        return note.RootElement.GetProperty("version").GetUInt32();
    }

    public static async Task<string> TitleAsync(IntegrationFixture fixture, Guid organizationId, Guid noteId)
    {
        return await Sql.ScalarAsync<string>(ConnectionString(fixture, organizationId), $"SELECT \"Title\" FROM \"Notes\" WHERE \"Id\" = '{noteId}'", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<long> ActivitiesAsync(IntegrationFixture fixture, Guid organizationId, string action)
    {
        return await Sql.ScalarAsync<long>(ConnectionString(fixture, organizationId), $"SELECT count(*) FROM \"OrganizationActivities\" WHERE \"Action\" = '{action}'", TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public static async Task<Guid> InsertAsync(IntegrationFixture fixture, Guid organizationId, Guid authorAccountId, string title, string body, DateTimeOffset editedAt, params (Guid ActorAccountId, string Action, DateTimeOffset OccurredAt)[] activities)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(activities);

        Note note = new()
        {
            Id = Guid.CreateVersion7(editedAt),
            Title = title,
            Body = body,
            AuthorAccountId = authorAccountId,
            CreatedAt = editedAt,
            EditedAt = editedAt,
        };

        OrganizationDbContext organization = OrganizationData.Open(ConnectionString(fixture, organizationId));
        await using (organization.ConfigureAwait(false))
        {
            _ = organization.Notes.Add(note);

            foreach ((Guid actorAccountId, string action, DateTimeOffset occurredAt) in activities)
            {
                _ = organization.OrganizationActivities.Add(new OrganizationActivity
                {
                    Id = Guid.CreateVersion7(occurredAt),
                    OccurredAt = occurredAt,
                    ActorAccountId = actorAccountId,
                    Action = action,
                    SubjectId = note.Id,
                });
            }

            _ = await organization.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return note.Id;
    }

    public static async Task<JsonDocument> ReadAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
    }
}