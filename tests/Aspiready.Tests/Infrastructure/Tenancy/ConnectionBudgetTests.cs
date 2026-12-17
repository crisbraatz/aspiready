using Aspiready.AppHost;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Core.Infrastructure.Tenancy;

namespace Aspiready.Tests.Infrastructure.Tenancy;

public sealed class ConnectionBudgetTests
{
    private const int Organizations = 100;

    private const int ApiReplicas = 1;

    private const int WorkerReplicas = 1;

    private const int SuperuserReservedConnections = 3;

    private const int OperationsHeadroom = 10;

    private const int BootstrapConnectionsPerOrganization = 1;

    [Fact]
    [Trait("Category", "Unit")]
    public void TheWorstCaseForTheVolumeTargetFitsTheConfiguredMaxConnections()
    {
        int processPools = PersistenceHostingExtensions.PlatformMaxPoolSize
            + MessagingHostingExtensions.RegistryMaxPoolSize
            + OrganizationConnectionFactory.MaintenanceMaxPoolSize
            + (Organizations * OrganizationConnectionFactory.MaxPoolSize);
        int bootstrap = PersistenceHostingExtensions.PlatformMaxPoolSize
            + MessagingHostingExtensions.RegistryMaxPoolSize
            + OrganizationConnectionFactory.MaintenanceMaxPoolSize
            + (Organizations * BootstrapConnectionsPerOrganization);

        int worstCase = ((ApiReplicas + WorkerReplicas) * processPools) + bootstrap + SuperuserReservedConnections + OperationsHeadroom;

        Assert.Equal(788, worstCase);
        Assert.True(worstCase <= PostgresConnectionLimit.MaxConnections, $"The worst case of {worstCase} connections exceeds max_connections={PostgresConnectionLimit.MaxConnections}.");
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void OrganizationDatabasesUseAPoolOfThree()
    {
        Assert.Equal(3, OrganizationConnectionFactory.MaxPoolSize);
    }
}