using System.Globalization;
using System.Net;
using System.Text.Json;

using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Organizations;

[Trait("Category", "Integration")]
public sealed class OrganizationPrivacyTests : IAsyncLifetime
{
    private const string AdministratorEmail = "privacy-admin@example.test";

    private const string ConfiguredName = "Zeta Privacy Corp";

    private const string RenamedName = "Omega Privacy Corp";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ConfiguringAndRenamingLeaveNoNamesOrAddressesInLogsOrAuditEntries()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Placeholder", "responsible@example.test", provisioned: true).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await OrganizationMembershipSeed.SignedInAsync(fixture, api, AdministratorEmail, seeded.Organization.Id).ConfigureAwait(true);
        string organizationPath = $"/api/organizations/{seeded.Organization.Id}";

        using HttpResponseMessage configured = await administrator.Session.PostAsync(organizationPath + "/configuration", new { name = ConfiguredName }).ConfigureAwait(true);
        using HttpResponseMessage details = await administrator.Session.GetAsync(organizationPath).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await details.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        string version = body.RootElement.GetProperty("version").GetUInt32().ToString(CultureInfo.InvariantCulture);
        using HttpResponseMessage renamed = await administrator.Session.RequestAsync(HttpMethod.Put, organizationPath + "/name", new { name = RenamedName }, ifMatch: version).ConfigureAwait(true);
        using HttpResponseMessage listed = await administrator.Session.GetAsync("/api/organizations").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, configured.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.OK, listed.StatusCode);
        Assert.DoesNotContain(fixture.Logs.Messages, ContainsPrivateText);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            List<AuditEntry> entries = await platform.AuditEntries.AsNoTracking().ToListAsync(cancellationToken).ConfigureAwait(true);
            string serialized = JsonSerializer.Serialize(entries);

            Assert.DoesNotContain(ConfiguredName, serialized, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(RenamedName, serialized, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(AdministratorEmail, serialized, StringComparison.OrdinalIgnoreCase);
        }
    }

    private static bool ContainsPrivateText(string message)
    {
        return message.Contains(ConfiguredName, StringComparison.OrdinalIgnoreCase)
            || message.Contains(RenamedName, StringComparison.OrdinalIgnoreCase)
            || message.Contains(AdministratorEmail, StringComparison.OrdinalIgnoreCase);
    }
}