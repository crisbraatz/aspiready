using Aspiready.Core.Features.Organizations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Infrastructure.Tenancy;

public sealed class DatabaseLocationConfiguration : IEntityTypeConfiguration<DatabaseLocation>
{
    public const int DatabaseNameMaxLength = 63;

    public void Configure(EntityTypeBuilder<DatabaseLocation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(location => location.OrganizationId);
        _ = builder.Property(location => location.OrganizationId).ValueGeneratedNever();
        _ = builder.Property(location => location.DatabaseName).HasMaxLength(DatabaseNameMaxLength).IsRequired();
        _ = builder.Property(location => location.SchemaVersion).HasMaxLength(150).IsRequired();
        _ = builder.Property(location => location.LastFailure).HasMaxLength(200);
        _ = builder.HasIndex(location => location.DatabaseName).IsUnique();

        _ = builder.HasOne<Organization>().WithOne().HasForeignKey<DatabaseLocation>(location => location.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}