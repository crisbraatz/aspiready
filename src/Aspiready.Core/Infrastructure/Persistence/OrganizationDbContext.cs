using Aspiready.Core.Features.Notes;
using Aspiready.Core.Features.Organizations.Activity;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Infrastructure.Persistence;

public sealed class OrganizationDbContext(DbContextOptions<OrganizationDbContext> options) : DbContext(options)
{
    public DbSet<Note> Notes { get; set; } = null!;

    public DbSet<OrganizationActivity> OrganizationActivities { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);

        base.OnModelCreating(modelBuilder);

        _ = modelBuilder.ApplyConfigurationsFromAssembly(typeof(OrganizationDbContext).Assembly, IsOrganizationDatabaseConfiguration);
    }

    internal static bool IsOrganizationDatabaseConfiguration(Type type)
    {
        return Attribute.IsDefined(type, typeof(OrganizationDatabaseAttribute), inherit: false);
    }
}