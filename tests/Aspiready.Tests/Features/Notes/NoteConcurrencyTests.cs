using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Notes;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Aspiready.Tests.Features.Notes;

[Trait("Category", "Integration")]
public sealed class NoteConcurrencyTests : IAsyncLifetime
{
    private const int Rounds = 5;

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
    public async Task TwoEditsWithTheSameVersionLeaveOneWinnerAndOne412()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        for (int round = 0; round < Rounds; round++)
        {
            Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, $"Original {round}").ConfigureAwait(true);
            uint version = await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

            HttpResponseMessage[] responses = await Task.WhenAll(
                NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId, $"First {round}", "a", version),
                NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId, $"Second {round}", "b", version)).ConfigureAwait(true);

            try
            {
                Assert.Equal([HttpStatusCode.OK, HttpStatusCode.PreconditionFailed], [.. responses.Select(response => response.StatusCode).Order()]);

                HttpResponseMessage loser = responses.Single(response => response.StatusCode == HttpStatusCode.PreconditionFailed);
                using JsonDocument problem = await ProblemAssert.HoldsAsync(loser, HttpStatusCode.PreconditionFailed, "note.versionMismatch").ConfigureAwait(true);
                string winner = (await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true))[..5];
                Assert.Equal(winner, responses[0].StatusCode == HttpStatusCode.OK ? "First" : "Secon");
            }
            finally
            {
                foreach (HttpResponseMessage response in responses)
                {
                    response.Dispose();
                }
            }
        }

        Assert.Equal(Rounds, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId, NoteActivityActions.Edited).ConfigureAwait(true));
        Assert.Equal(Rounds * 2, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnEditRacingADeleteEndsWithTheNoteDeletedAndOneDeletedEntry()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);

        for (int round = 0; round < Rounds; round++)
        {
            Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, $"Original {round}").ConfigureAwait(true);
            uint version = await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

            HttpResponseMessage[] responses = await Task.WhenAll(
                NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId, $"Edited {round}", "a", version),
                NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId)).ConfigureAwait(true);

            try
            {
                Assert.Equal(HttpStatusCode.NoContent, responses[1].StatusCode);
                Assert.Contains(responses[0].StatusCode, new[] { HttpStatusCode.OK, HttpStatusCode.NotFound });
            }
            finally
            {
                foreach (HttpResponseMessage response in responses)
                {
                    response.Dispose();
                }
            }
        }

        Assert.Equal(0, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        Assert.Equal(Rounds, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId, NoteActivityActions.Deleted).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnEditWaitingForTheRowLockSeesTheVersionTheCommittedChangeLeft()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Original").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId).ConfigureAwait(true);

        OrganizationDbContext organization = OrganizationData.Open(NoteScenario.ConnectionString(fixture, scenario.OrganizationId));
        await using (organization.ConfigureAwait(true))
        {
            IDbContextTransaction transaction = await organization.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(true);
            await using (transaction.ConfigureAwait(true))
            {
                await NoteRowLock.AcquireAsync(organization, noteId, cancellationToken).ConfigureAwait(true);
                _ = await organization.Database.ExecuteSqlAsync($"UPDATE \"Notes\" SET \"Title\" = 'Changed elsewhere' WHERE \"Id\" = {noteId}", cancellationToken).ConfigureAwait(true);

                Task<HttpResponseMessage> request = NoteScenario.EditAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId, "Late", "x", version);

                await LockWaiters.WaitForOneAsync(fixture, cancellationToken).ConfigureAwait(true);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(true);

                using HttpResponseMessage response = await request.ConfigureAwait(true);

                using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.PreconditionFailed, "note.versionMismatch").ConfigureAwait(true);
            }
        }

        Assert.Equal("Changed elsewhere", await NoteScenario.TitleAsync(fixture, scenario.OrganizationId, noteId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task ADeleteWaitingForTheRowLockFindsTheNoteGoneAndWritesNothing()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        Guid noteId = await NoteScenario.CreateNoteAsync(scenario.Administrator.Session, scenario.OrganizationId, "Original").ConfigureAwait(true);

        OrganizationDbContext organization = OrganizationData.Open(NoteScenario.ConnectionString(fixture, scenario.OrganizationId));
        await using (organization.ConfigureAwait(true))
        {
            IDbContextTransaction transaction = await organization.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(true);
            await using (transaction.ConfigureAwait(true))
            {
                await NoteRowLock.AcquireAsync(organization, noteId, cancellationToken).ConfigureAwait(true);
                _ = await organization.Database.ExecuteSqlAsync($"DELETE FROM \"Notes\" WHERE \"Id\" = {noteId}", cancellationToken).ConfigureAwait(true);

                Task<HttpResponseMessage> request = NoteScenario.DeleteAsync(scenario.Administrator.Session, scenario.OrganizationId, noteId);

                await LockWaiters.WaitForOneAsync(fixture, cancellationToken).ConfigureAwait(true);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(true);

                using HttpResponseMessage response = await request.ConfigureAwait(true);

                using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
            }
        }

        Assert.Equal(0, await NoteScenario.ActivitiesAsync(fixture, scenario.OrganizationId, NoteActivityActions.Deleted).ConfigureAwait(true));
    }
}