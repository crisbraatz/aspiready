using System.Net;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Organizations.Members;

[Trait("Category", "Integration")]
public sealed class MembershipConcurrencyTests : IAsyncLifetime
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
    [InlineData("demote")]
    [InlineData("block")]
    [InlineData("remove")]
    public async Task TwoAdministratorsRemovingEachOthersAdministratorRoleAtOnceLeaveExactlyOne(string operation)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture).ConfigureAwait(true);
        using SeededAccount second = await scenario.SignInAsync("second@example.test", MembershipRole.Administrator, name: "Sara Second").ConfigureAwait(true);
        Membership first = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, scenario.Administrator.AccountId).ConfigureAwait(true);
        Membership other = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, second.AccountId).ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(
            Fire(scenario.Administrator.Session, scenario, second.AccountId, other, operation),
            Fire(second.Session, scenario, scenario.Administrator.AccountId, first, operation)).ConfigureAwait(true);

        try
        {
            HttpStatusCode success = string.Equals(operation, "remove", StringComparison.Ordinal) ? HttpStatusCode.NoContent : HttpStatusCode.OK;

            Assert.Equal(1, responses.Count(response => response.StatusCode == success));
            Assert.Equal(1, responses.Count(response => response.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.Forbidden or HttpStatusCode.NotFound));

            Membership a = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, scenario.Administrator.AccountId).ConfigureAwait(true);
            Membership b = await MembershipChangeSupport.ReadAsync(fixture, scenario.OrganizationId, second.AccountId).ConfigureAwait(true);

            Assert.Equal(1, new[] { a, b }.Count(membership => membership is { Role: MembershipRole.Administrator, Status: MembershipStatus.Active }));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    private static async Task<HttpResponseMessage> Fire(ApiSession session, MemberScenario scenario, Guid target, Membership membership, string operation)
    {
        string ifMatch = MembershipChangeSupport.IfMatch(membership);
        string path = $"{scenario.MembersPath}/{target}";

        return operation switch
        {
            "demote" => await session.RequestAsync(HttpMethod.Put, $"{path}/role", new { role = "member" }, ifMatch: ifMatch).ConfigureAwait(false),
            "block" => await session.RequestAsync(HttpMethod.Post, $"{path}/block", new { }, ifMatch: ifMatch).ConfigureAwait(false),
            _ => await session.RequestAsync(HttpMethod.Delete, path, ifMatch: ifMatch).ConfigureAwait(false),
        };
    }
}