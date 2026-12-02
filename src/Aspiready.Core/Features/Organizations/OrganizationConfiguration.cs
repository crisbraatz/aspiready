using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Organizations;

public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public const int NameMaxLength = 200;

    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(organization => organization.Id);
        _ = builder.Property(organization => organization.Id).ValueGeneratedNever();
        _ = builder.Property(organization => organization.Name).HasMaxLength(NameMaxLength);
        _ = builder.Property(organization => organization.Status).HasConversion<string>().HasMaxLength(32);
        _ = builder.Property(organization => organization.Version).IsRowVersion();

        _ = builder.HasIndex(organization => organization.IsInitial)
            .IsUnique()
            .HasFilter("\"IsInitial\"");
    }
}