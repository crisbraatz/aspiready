using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Notes.Writing.CreateNote;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Organizations.Workspace;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Features.Organizations.Workspace;

[Trait("Category", "Integration")]
public sealed class OrganizationWorkspaceTests : IAsyncLifetime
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
    public async Task AMemberReachesTheirOrganizationDatabaseWithTheRoleTheGateResolved()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount plain = await scenario.SignInAsync("plain@example.test").ConfigureAwait(true);
        OrganizationMember? seen = null;

        AsyncServiceScope services = scenario.Api.Services.CreateAsyncScope();
        await using (services.ConfigureAwait(true))
        {
            OrganizationWorkspace workspace = services.ServiceProvider.GetRequiredService<OrganizationWorkspace>();

            OrganizationWorkspaceResult<NoteDetail> result = await workspace.InvokeAsync<NoteDetail>(
                plain.AccountId,
                scenario.OrganizationId,
                member =>
                {
                    seen = member;

                    return new CreateNoteCommand(member, "From the gate", string.Empty);
                },
                cancellationToken).ConfigureAwait(true);

            Assert.Equal(OrganizationWorkspaceOutcome.Succeeded, result.Outcome);
            Assert.Equal("From the gate", result.Value!.Title);
        }

        Assert.NotNull(seen);
        Assert.Equal(plain.AccountId, seen.AccountId);
        Assert.Equal(scenario.OrganizationId, seen.OrganizationId);
        Assert.Equal(MembershipRole.Member, seen.Role);
        Assert.False(seen.IsAdministrator);
        Assert.Equal(1, await NoteScenario.NotesAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnAdministratorGetsTheAdministratorRole()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        OrganizationMember? seen = null;

        AsyncServiceScope services = scenario.Api.Services.CreateAsyncScope();
        await using (services.ConfigureAwait(true))
        {
            OrganizationWorkspace workspace = services.ServiceProvider.GetRequiredService<OrganizationWorkspace>();

            _ = await workspace.InvokeAsync<NoteDetail>(
                scenario.Administrator.AccountId,
                scenario.OrganizationId,
                member =>
                {
                    seen = member;

                    return new CreateNoteCommand(member, "Admin note", string.Empty);
                },
                cancellationToken).ConfigureAwait(true);
        }

        Assert.True(seen?.IsAdministrator);
    }

    [Fact]
    public async Task ANonMemberNeverBuildsTheMessageOrReachesTheOrganizationDatabase()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, provisioned: true).ConfigureAwait(true);
        using SeededAccount outsider = await scenario.SignInAsync("outsider@example.test", member: false).ConfigureAwait(true);
        bool built = false;

        AsyncServiceScope services = scenario.Api.Services.CreateAsyncScope();
        await using (services.ConfigureAwait(true))
        {
            OrganizationWorkspace workspace = services.ServiceProvider.GetRequiredService<OrganizationWorkspace>();

            OrganizationWorkspaceResult<NoteDetail> result = await workspace.InvokeAsync<NoteDetail>(
                outsider.AccountId,
                scenario.OrganizationId,
                member =>
                {
                    built = true;

                    return new CreateNoteCommand(member, "Never", string.Empty);
                },
                cancellationToken).ConfigureAwait(true);

            Assert.Equal(OrganizationWorkspaceOutcome.NotFound, result.Outcome);
            Assert.Null(result.Value);
        }

        Assert.False(built);
        await NoteScenario.AssertNothingWrittenAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnOrganizationWithoutAReadyDatabaseIsUnavailableForItsMembers()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        bool built = false;

        AsyncServiceScope services = scenario.Api.Services.CreateAsyncScope();
        await using (services.ConfigureAwait(true))
        {
            OrganizationWorkspace workspace = services.ServiceProvider.GetRequiredService<OrganizationWorkspace>();

            OrganizationWorkspaceResult<NoteDetail> result = await workspace.InvokeAsync<NoteDetail>(
                scenario.Administrator.AccountId,
                scenario.OrganizationId,
                member =>
                {
                    built = true;

                    return new CreateNoteCommand(member, "Never", string.Empty);
                },
                cancellationToken).ConfigureAwait(true);

            Assert.Equal(OrganizationWorkspaceOutcome.Unavailable, result.Outcome);
        }

        Assert.False(built);
    }
}