using Aspiready.Core.Features.Accounts;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Organizations;

public sealed class MembershipConfiguration : IEntityTypeConfiguration<Membership>
{
    public const string OrganizationStatusIndexName = "IX_Memberships_OrganizationId_Status";

    public void Configure(EntityTypeBuilder<Membership> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(membership => new { membership.AccountId, membership.OrganizationId });
        _ = builder.Property(membership => membership.Role).HasConversion<string>().HasMaxLength(32);
        _ = builder.Property(membership => membership.Status).HasConversion<string>().HasMaxLength(32);
        _ = builder.Property(membership => membership.Version).IsRowVersion();

        _ = builder.HasIndex(membership => new { membership.OrganizationId, membership.Status }, OrganizationStatusIndexName);

        _ = builder.HasOne<Account>().WithMany().HasForeignKey(membership => membership.AccountId).OnDelete(DeleteBehavior.Restrict);
        _ = builder.HasOne<Organization>().WithMany().HasForeignKey(membership => membership.OrganizationId).OnDelete(DeleteBehavior.Restrict);
    }
}