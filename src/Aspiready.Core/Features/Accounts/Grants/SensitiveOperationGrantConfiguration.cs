using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Accounts.Grants;

public sealed class SensitiveOperationGrantConfiguration : IEntityTypeConfiguration<SensitiveOperationGrant>
{
    public const int ActionMaxLength = 64;

    public const int ResourceIdMaxLength = 128;

    public void Configure(EntityTypeBuilder<SensitiveOperationGrant> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(grant => grant.Id);
        _ = builder.Property(grant => grant.Id).ValueGeneratedNever();
        _ = builder.Property(grant => grant.Action).HasMaxLength(ActionMaxLength).IsRequired();
        _ = builder.Property(grant => grant.ResourceId).HasMaxLength(ResourceIdMaxLength);
        _ = builder.Property(grant => grant.State).HasConversion<string>().HasMaxLength(32);

        _ = builder.HasIndex(grant => new { grant.AccountId, grant.State });
        _ = builder.HasIndex(grant => grant.ExpiresAt);

        _ = builder.HasOne<Account>().WithMany().HasForeignKey(grant => grant.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}