using System.Net;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Features.Organizations.Members;
using Aspiready.Tests.Features.Platform.Accounts;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Aspiready.Tests.Features.Accounts.Deletion;

[Trait("Category", "Integration")]
public sealed class AccountDeletionConcurrencyTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await AccountDeletionFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TwoLastAdministratorsDeletingAtOnceLeaveExactlyOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount second = await scenario.SignInAsync("second@example.test", MembershipRole.Administrator).ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(
            AccountDeletionFlow.DeleteAsync(fixture, scenario.Administrator, "administrator@example.test"),
            AccountDeletionFlow.DeleteAsync(fixture, second, "second@example.test")).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.NoContent));
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
            Assert.Equal(1, await ActiveAdministratorsAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task TwoSolePlatformAdministratorsDeletingAtOnceLeaveExactlyOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "first-platform@example.test").ConfigureAwait(true);
        using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "second-platform@example.test").ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(
            AccountDeletionFlow.DeleteAsync(fixture, first, "first-platform@example.test"),
            AccountDeletionFlow.DeleteAsync(fixture, second, "second-platform@example.test")).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.NoContent));
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
            Assert.Equal(1, await ActivePlatformAdministratorsAsync(fixture).ConfigureAwait(true));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task ADeletionRacingADemotionByTheSameAdministratorNeverLeavesAnOrganizationWithoutOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount second = await scenario.SignInAsync("second@example.test", MembershipRole.Administrator).ConfigureAwait(true);
        Membership target = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, second.AccountId).ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(
            AccountDeletionFlow.DeleteAsync(fixture, scenario.Administrator, "administrator@example.test"),
            scenario.Administrator.Session.RequestAsync(HttpMethod.Put, $"{scenario.MembersPath}/{second.AccountId}/role", new { role = "member" }, ifMatch: MembershipChangeSupport.IfMatch(target))).ConfigureAwait(true);

        try
        {
            Assert.DoesNotContain(responses, response => (int)response.StatusCode >= 500);
            Assert.True(await ActiveAdministratorsAsync(fixture, scenario.OrganizationId).ConfigureAwait(true) >= 1);
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task ADeletionRacingAPlatformRevokeByTheSameAdministratorNeverLeavesThePlatformWithoutOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "first-platform@example.test").ConfigureAwait(true);
        using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "second-platform@example.test").ConfigureAwait(true);
        Guid revokeGrant = await GrantFlow.SeedGrantedAsync(fixture, first.AccountId, SensitiveOperations.PlatformAdministratorRevoke, second.AccountId.ToString()).ConfigureAwait(true);
        string version = PlatformAccountChangeSupport.IfMatch(await PlatformAccountChangeSupport.ReadAsync(fixture, second.AccountId).ConfigureAwait(true));

        HttpResponseMessage[] responses = await Task.WhenAll(
            AccountDeletionFlow.DeleteAsync(fixture, first, "first-platform@example.test"),
            PlatformAccountChangeSupport.RevokeAdministratorAsync(first.Session, second.AccountId, version, revokeGrant)).ConfigureAwait(true);

        try
        {
            Assert.DoesNotContain(responses, response => (int)response.StatusCode >= 500);
            Assert.True(await ActivePlatformAdministratorsAsync(fixture).ConfigureAwait(true) >= 1);
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    [Fact]
    public async Task ADeletionWaitingForTheMembershipLockChecksTheAdministratorsAgainAfterIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount second = await scenario.SignInAsync("second@example.test", MembershipRole.Administrator).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            IDbContextTransaction transaction = await platform.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(true);
            await using (transaction.ConfigureAwait(true))
            {
                await MembershipLock.AcquireAsync(platform, scenario.OrganizationId, cancellationToken).ConfigureAwait(true);
                _ = await platform.Memberships
                    .Where(membership => membership.OrganizationId == scenario.OrganizationId && membership.AccountId == second.AccountId)
                    .ExecuteUpdateAsync(setters => setters.SetProperty(membership => membership.Role, MembershipRole.Member), cancellationToken)
                    .ConfigureAwait(true);

                Task<HttpResponseMessage> request = AccountDeletionFlow.DeleteAsync(fixture, scenario.Administrator, "administrator@example.test");

                await LockWaiters.WaitForOneAsync(fixture, cancellationToken).ConfigureAwait(true);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(true);

                using HttpResponseMessage response = await request.ConfigureAwait(true);

                using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "account.deletion.blocked").ConfigureAwait(true);
            }
        }

        Assert.Equal(AccountStatus.Active, (await AccountDeletionFlow.AccountAsync(fixture, scenario.Administrator.AccountId).ConfigureAwait(true)).Status);
    }

    [Fact]
    public async Task ADeletionWaitingForThePlatformAdministratorLockChecksThemAgainAfterIt()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "first-platform@example.test").ConfigureAwait(true);
        using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "second-platform@example.test").ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            IDbContextTransaction transaction = await platform.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(true);
            await using (transaction.ConfigureAwait(true))
            {
                await PlatformAdministratorLock.AcquireAsync(platform, cancellationToken).ConfigureAwait(true);
                _ = await platform.PlatformAdministrators.Where(administrator => administrator.AccountId == second.AccountId).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(true);

                Task<HttpResponseMessage> request = AccountDeletionFlow.DeleteAsync(fixture, first.Session, first.AccountId, "first-platform@example.test");

                await LockWaiters.WaitForOneAsync(fixture, cancellationToken).ConfigureAwait(true);
                await transaction.CommitAsync(cancellationToken).ConfigureAwait(true);

                using HttpResponseMessage response = await request.ConfigureAwait(true);

                using System.Text.Json.JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "account.deletion.blocked").ConfigureAwait(true);
            }
        }

        Assert.Equal(1, await ActivePlatformAdministratorsAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task ManyMembersDeletingWhileAnAdministratorRemovesThemAnswerWithoutDeadlockOrServerError()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        SeededAccount[] members = await SignInAdministratorsAsync(scenario, 6).ConfigureAwait(true);

        try
        {
            HttpResponseMessage[] responses = await DeleteAndRemoveAsync(fixture, scenario, members).ConfigureAwait(true);

            try
            {
                Assert.DoesNotContain(responses, response => (int)response.StatusCode >= 500);
                Assert.True(await ActiveAdministratorsAsync(fixture, scenario.OrganizationId).ConfigureAwait(true) >= 1);
            }
            finally
            {
                foreach (HttpResponseMessage response in responses)
                {
                    response.Dispose();
                }
            }
        }
        finally
        {
            foreach (SeededAccount member in members)
            {
                member.Dispose();
            }
        }
    }

    private static async Task<SeededAccount[]> SignInAdministratorsAsync(MemberScenario scenario, int count)
    {
        List<SeededAccount> members = [];

        for (int index = 0; index < count; index++)
        {
            members.Add(await scenario.SignInAsync(MemberAddress(index), MembershipRole.Administrator).ConfigureAwait(false));
        }

        return [.. members];
    }

    private static async Task<HttpResponseMessage[]> DeleteAndRemoveAsync(IntegrationFixture fixture, MemberScenario scenario, SeededAccount[] members)
    {
        List<Task<HttpResponseMessage>> requests = [];

        for (int index = 0; index < members.Length; index++)
        {
            requests.Add(AccountDeletionFlow.DeleteAsync(fixture, members[index], MemberAddress(index)));
        }

        foreach (SeededAccount member in members.Take(3))
        {
            Membership membership = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, member.AccountId).ConfigureAwait(false);

            requests.Add(scenario.Administrator.Session.RequestAsync(HttpMethod.Delete, $"{scenario.MembersPath}/{member.AccountId}", ifMatch: MembershipChangeSupport.IfMatch(membership)));
        }

        return await Task.WhenAll(requests).ConfigureAwait(false);
    }

    private static string MemberAddress(int index)
    {
        return $"member{index}@example.test";
    }

    private static async Task<int> ActiveAdministratorsAsync(IntegrationFixture fixture, Guid organizationId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Memberships
                .CountAsync(
                    membership => membership.OrganizationId == organizationId
                        && membership.Role == MembershipRole.Administrator
                        && membership.Status == MembershipStatus.Active
                        && platform.Users.Any(account => account.Id == membership.AccountId && account.Status == AccountStatus.Active),
                    TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static async Task<int> ActivePlatformAdministratorsAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.PlatformAdministrators
                .CountAsync(administrator => platform.Users.Any(account => account.Id == administrator.AccountId && account.Status == AccountStatus.Active), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }
}