using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Accounts.Totp;

public sealed class TotpCodeUseConfiguration : IEntityTypeConfiguration<TotpCodeUse>
{
    public const int CodeHashMaxLength = 64;

    public void Configure(EntityTypeBuilder<TotpCodeUse> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(use => new { use.AccountId, use.CodeHash });
        _ = builder.Property(use => use.CodeHash).HasMaxLength(CodeHashMaxLength).IsRequired();

        _ = builder.HasIndex(use => use.ExpiresAt);

        _ = builder.HasOne<Account>().WithMany().HasForeignKey(use => use.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}