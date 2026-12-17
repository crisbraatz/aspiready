using Aspiready.Core.Infrastructure.Tenancy;

namespace Aspiready.Tests.Infrastructure.Tenancy;

[Trait("Category", "Unit")]
public sealed class OrganizationDatabaseNameTests
{
    [Fact]
    public void NamesComeFromTheGuidOnly()
    {
        Guid organizationId = Guid.Parse("01234567-89ab-cdef-0123-456789abcdef");

        Assert.Equal("org_0123456789abcdef0123456789abcdef", OrganizationDatabaseName.For(organizationId));
        Assert.True(OrganizationDatabaseName.IsValid(OrganizationDatabaseName.For(organizationId)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("platform")]
    [InlineData("org_0123456789ABCDEF0123456789ABCDEF")]
    [InlineData("org_0123456789abcdef0123456789abcde")]
    [InlineData("org_0123456789abcdef0123456789abcdef0")]
    [InlineData("org_0123456789abcdef0123456789abcdeg")]
    [InlineData("org_0123456789abcdef0123456789abcdef\n")]
    [InlineData("org_0123456789abcdef0123456789abcdef\"; DROP DATABASE platform; --")]
    public void AnythingElseIsRejected(string? name)
    {
        Assert.False(OrganizationDatabaseName.IsValid(name));
    }

    [Fact]
    public void RequireThrowsForInvalidNames()
    {
        _ = Assert.Throws<ArgumentException>(() => OrganizationDatabaseName.Require("platform"));
    }

    [Fact]
    public async Task TheProvisionerRefusesAnInvalidDatabaseNameBeforeTouchingTheServer()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        OrganizationConnectionFactory connections = new(fixture.ServerConnectionString, "tests");
        await using (connections.ConfigureAwait(true))
        {
            OrganizationDatabaseProvisioner provisioner = new(connections);

            _ = await Assert.ThrowsAsync<ArgumentException>(() => provisioner.MigrateAsync("platform", TestContext.Current.CancellationToken)).ConfigureAwait(true);
        }
    }
}