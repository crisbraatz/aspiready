using System.Net;

using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Aspiready.Tests.Features.Organizations.Members;

[Trait("Category", "Integration")]
public sealed class MembershipAuthorizationRaceTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await MembershipChangeContract.InitializeAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("block")]
    [InlineData("invite")]
    public async Task AnAdministratorDemotedWhileTheirRequestWaitsForTheLockIsRefused(string operation)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount actor = await scenario.SignInAsync("actor@example.test", MembershipRole.Administrator, name: "Aria Actor").ConfigureAwait(true);
        Guid target = await scenario.AddMemberAsync("target@example.test", "Tiago Target").ConfigureAwait(true);
        Membership before = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, target).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            IDbContextTransaction transaction = await platform.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(true);
            await using (transaction.ConfigureAwait(true))
            {
                await MembershipLock.AcquireAsync(platform, scenario.OrganizationId, cancellationToken).ConfigureAwait(true);
                Membership demoted = await platform.Memberships.SingleAsync(membership => membership.OrganizationId == scenario.OrganizationId && membership.AccountId == actor.AccountId, cancellationToken).ConfigureAwait(true);
                demoted.Role = MembershipRole.Member;
                _ = await platform.SaveChangesAsync(cancellationToken).ConfigureAwait(true);

                Task<HttpResponseMessage> request = string.Equals(operation, "block", StringComparison.Ordinal)
                    ? actor.Session.RequestAsync(HttpMethod.Post, $"{scenario.MembersPath}/{target}/block", new { }, ifMatch: MembershipChangeSupport.IfMatch(before))
                    : actor.Session.PostAsync(scenario.InvitationsPath, new { email = "invitee@example.test", role = "member", language = "en" });

                await LockWaiters.WaitForOneAsync(fixture, cancellationToken).ConfigureAwait(true);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(true);

                using HttpResponseMessage response = await request.ConfigureAwait(true);

                using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Forbidden, "authorization.forbidden").ConfigureAwait(true);
            }
        }

        await MembershipChangeContract.AssertUnchangedAsync(fixture, scenario, target, before).ConfigureAwait(true);
        Assert.Empty(await MemberInvitationSeed.ForOrganizationAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
    }
}