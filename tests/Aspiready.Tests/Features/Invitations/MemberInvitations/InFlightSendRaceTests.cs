using System.Net;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Aspiready.Tests.Features.Invitations.MemberInvitations;

[Trait("Category", "Integration")]
public sealed class InFlightSendRaceTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("resend")]
    [InlineData("cancel")]
    public async Task ManagingAnInvitationWhileItsEmailIsBeingSentWaitsAndSucceeds(string operation)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededInvitation seeded = await MemberInvitationSeed.AddAsync(fixture, scenario.OrganizationId, "invitee@example.test", sent: false).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            IDbContextTransaction transaction = await platform.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(true);
            await using (transaction.ConfigureAwait(true))
            {
                Invitation sending = await platform.Invitations.SingleAsync(invitation => invitation.Id == seeded.Invitation.Id, cancellationToken).ConfigureAwait(true);
                sending.TokenHash = TokenHasher.Hash("in-flight");
                sending.SentAt = DateTimeOffset.UtcNow;
                _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

                Task<HttpResponseMessage> request = string.Equals(operation, "resend", StringComparison.Ordinal)
                    ? scenario.Administrator.Session.PostAsync($"{scenario.InvitationsPath}/{seeded.Invitation.Id}/resend", body: null)
                    : scenario.Administrator.Session.RequestAsync(HttpMethod.Delete, $"{scenario.InvitationsPath}/{seeded.Invitation.Id}");

                await LockWaiters.WaitForOneAsync(fixture, cancellationToken).ConfigureAwait(true);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(true);

                using HttpResponseMessage response = await request.ConfigureAwait(true);

                Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
            }
        }

        Invitation[] invitations = await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true);

        Assert.Equal(InvitationState.Revoked, invitations.Single(invitation => invitation.Id == seeded.Invitation.Id).State);
    }
}