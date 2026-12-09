using System.Net;

using Aspiready.Core.Features.Organizations;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Features.Platform.Organizations;

[Trait("Category", "Integration")]
public sealed class OrganizationStatusConcurrencyTests : IAsyncLifetime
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

    [Theory]
    [InlineData(OrganizationStatus.Active)]
    [InlineData(OrganizationStatus.Suspended)]
    public async Task TheSameChangeWithTheSameVersionAtOnceHasOneWinnerAndOne412(OrganizationStatus start)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using MemberScenario scenario = await MemberScenario.CreateAsync(fixture, status: start).ConfigureAwait(true);
        using SeededAccount first = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "first-admin@example.test").ConfigureAwait(true);
        using SeededAccount second = await PlatformAdministratorSeed.SignedInAsync(fixture, scenario.Api, "second-admin@example.test").ConfigureAwait(true);
        string version = OrganizationStatusSupport.IfMatch(await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true));
        bool suspend = start == OrganizationStatus.Active;

        HttpResponseMessage[] responses = await Task.WhenAll(
            Fire(first.Session, scenario.OrganizationId, version, suspend),
            Fire(second.Session, scenario.OrganizationId, version, suspend)).ConfigureAwait(true);

        try
        {
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.OK));
            Assert.Equal(1, responses.Count(response => response.StatusCode == HttpStatusCode.PreconditionFailed));
            Assert.Equal(suspend ? OrganizationStatus.Suspended : OrganizationStatus.Active, (await OrganizationStatusSupport.ReadAsync(fixture, scenario.OrganizationId).ConfigureAwait(true)).Status);
            _ = Assert.Single(await OrganizationStatusSupport.AuditAsync(fixture, suspend ? Core.Features.Audit.AuditActions.OrganizationSuspended : Core.Features.Audit.AuditActions.OrganizationReactivated).ConfigureAwait(true));
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }
    }

    private static Task<HttpResponseMessage> Fire(ApiSession session, Guid organizationId, string version, bool suspend)
    {
        return suspend
            ? OrganizationStatusSupport.SuspendAsync(session, organizationId, version)
            : OrganizationStatusSupport.ReactivateAsync(session, organizationId, version);
    }
}