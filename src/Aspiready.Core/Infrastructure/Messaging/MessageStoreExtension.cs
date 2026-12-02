using Aspiready.Core.Infrastructure.Tenancy;

using Wolverine;

namespace Aspiready.Core.Infrastructure.Messaging;

public sealed class MessageStoreExtension(MessageStoreHandle store, OrganizationTenantSource tenantSource) : IWolverineExtension
{
    public void Configure(WolverineOptions options)
    {
        _ = store.Persistence.RegisterTenants(tenantSource);
    }
}