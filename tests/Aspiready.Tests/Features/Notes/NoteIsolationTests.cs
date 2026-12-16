using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Notes;

[Trait("Category", "Integration")]
public sealed class NoteIsolationTests : IAsyncLifetime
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
    public async Task NotesCreatedInTwoOrganizationsLandOnlyInTheirOwnDatabases()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario first = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        SeededOrganization second = await OrganizationSeed.SeedAsync(fixture, "Second", "owner2@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount secondAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, first.Api, "second-admin@example.test", second.Organization.Id).ConfigureAwait(true);

        using HttpResponseMessage firstResponse = await NoteScenario.CreateAsync(first.Administrator.Session, first.OrganizationId, "Only in the first", "one").ConfigureAwait(true);
        using HttpResponseMessage secondResponse = await NoteScenario.CreateAsync(secondAdministrator.Session, second.Organization.Id, "Only in the second", "two").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, firstResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Created, secondResponse.StatusCode);
        Assert.Equal("Only in the first", await Sql.ScalarAsync<string>(NoteScenario.ConnectionString(fixture, first.OrganizationId), "SELECT \"Title\" FROM \"Notes\"", cancellationToken).ConfigureAwait(true));
        Assert.Equal("Only in the second", await Sql.ScalarAsync<string>(NoteScenario.ConnectionString(fixture, second.Organization.Id), "SELECT \"Title\" FROM \"Notes\"", cancellationToken).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, first.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, second.Organization.Id).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, first.OrganizationId).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, second.Organization.Id).ConfigureAwait(true));
    }

    [Fact]
    public async Task AMemberOfOneOrganizationCannotCreateNotesInAnother()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario first = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        SeededOrganization second = await OrganizationSeed.SeedAsync(fixture, "Second", "owner2@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);

        using HttpResponseMessage response = await NoteScenario.CreateAsync(first.Administrator.Session, second.Organization.Id, "Smuggled", "body").ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        await NoteScenario.AssertNothingWrittenAsync(fixture, second.Organization.Id).ConfigureAwait(true);
        await NoteScenario.AssertNothingWrittenAsync(fixture, first.OrganizationId).ConfigureAwait(true);
    }

    [Fact]
    public async Task ListAndGetNeverShowNotesOfAnotherOrganization()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario first = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        SeededOrganization second = await OrganizationSeed.SeedAsync(fixture, "Second", "owner2@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount secondAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, first.Api, "second-admin@example.test", second.Organization.Id).ConfigureAwait(true);
        Guid firstNote = await NoteScenario.CreateNoteAsync(first.Administrator.Session, first.OrganizationId, "Only in the first").ConfigureAwait(true);
        Guid secondNote = await NoteScenario.CreateNoteAsync(secondAdministrator.Session, second.Organization.Id, "Only in the second").ConfigureAwait(true);

        using HttpResponseMessage firstList = await NoteScenario.ListAsync(first.Administrator.Session, first.OrganizationId).ConfigureAwait(true);
        using HttpResponseMessage secondList = await NoteScenario.ListAsync(secondAdministrator.Session, second.Organization.Id).ConfigureAwait(true);
        using HttpResponseMessage foreign = await NoteScenario.GetAsync(first.Administrator.Session, first.OrganizationId, secondNote).ConfigureAwait(true);
        using HttpResponseMessage foreignOrganization = await NoteScenario.GetAsync(first.Administrator.Session, second.Organization.Id, secondNote).ConfigureAwait(true);
        using HttpResponseMessage own = await NoteScenario.GetAsync(first.Administrator.Session, first.OrganizationId, firstNote).ConfigureAwait(true);

        using JsonDocument firstBody = await NoteScenario.ReadAsync(firstList).ConfigureAwait(true);
        using JsonDocument secondBody = await NoteScenario.ReadAsync(secondList).ConfigureAwait(true);
        Assert.Equal(firstNote, Assert.Single(firstBody.RootElement.GetProperty("items").EnumerateArray()).GetProperty("noteId").GetGuid());
        Assert.Equal(secondNote, Assert.Single(secondBody.RootElement.GetProperty("items").EnumerateArray()).GetProperty("noteId").GetGuid());
        using JsonDocument notFound = await ProblemAssert.HoldsAsync(foreign, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
        using JsonDocument noAccess = await ProblemAssert.HoldsAsync(foreignOrganization, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
    }

    [Fact]
    public async Task EditAndDeleteWithTheIdOfAnotherOrganizationsNoteChangeNothingThere()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario first = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        SeededOrganization second = await OrganizationSeed.SeedAsync(fixture, "Second", "owner2@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount secondAdministrator = await OrganizationMembershipSeed.SignedInAsync(fixture, first.Api, "second-admin@example.test", second.Organization.Id).ConfigureAwait(true);
        Guid secondNote = await NoteScenario.CreateNoteAsync(secondAdministrator.Session, second.Organization.Id, "Only in the second", "body").ConfigureAwait(true);
        uint version = await NoteScenario.VersionAsync(secondAdministrator.Session, second.Organization.Id, secondNote).ConfigureAwait(true);

        using HttpResponseMessage edit = await NoteScenario.EditAsync(first.Administrator.Session, first.OrganizationId, secondNote, "Hijacked", "x", version).ConfigureAwait(true);
        using HttpResponseMessage delete = await NoteScenario.DeleteAsync(first.Administrator.Session, first.OrganizationId, secondNote).ConfigureAwait(true);
        using HttpResponseMessage editElsewhere = await NoteScenario.EditAsync(first.Administrator.Session, second.Organization.Id, secondNote, "Hijacked", "x", version).ConfigureAwait(true);
        using HttpResponseMessage deleteElsewhere = await NoteScenario.DeleteAsync(first.Administrator.Session, second.Organization.Id, secondNote).ConfigureAwait(true);

        using JsonDocument editProblem = await ProblemAssert.HoldsAsync(edit, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
        using JsonDocument deleteProblem = await ProblemAssert.HoldsAsync(delete, HttpStatusCode.NotFound, "note.notFound").ConfigureAwait(true);
        using JsonDocument editElsewhereProblem = await ProblemAssert.HoldsAsync(editElsewhere, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        using JsonDocument deleteElsewhereProblem = await ProblemAssert.HoldsAsync(deleteElsewhere, HttpStatusCode.NotFound, "organization.notFound").ConfigureAwait(true);
        Assert.Equal("Only in the second", await NoteScenario.TitleAsync(fixture, second.Organization.Id, secondNote).ConfigureAwait(true));
        Assert.Equal(1, await NoteScenario.ActivitiesAsync(fixture, second.Organization.Id).ConfigureAwait(true));
        await NoteScenario.AssertNothingWrittenAsync(fixture, first.OrganizationId).ConfigureAwait(true);
    }
}