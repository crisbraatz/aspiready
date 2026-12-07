using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Accounts.Recovery;

public sealed class AccountRecoveryConfiguration : IEntityTypeConfiguration<AccountRecovery>
{
    public const int HashMaxLength = 64;

    public const int StageMaxLength = 16;

    public void Configure(EntityTypeBuilder<AccountRecovery> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(recovery => recovery.Id);
        _ = builder.Property(recovery => recovery.Id).ValueGeneratedNever();
        _ = builder.Property(recovery => recovery.EmailHash).HasMaxLength(HashMaxLength).IsRequired();
        _ = builder.Property(recovery => recovery.Stage).HasConversion<string>().HasMaxLength(StageMaxLength);
        _ = builder.Property(recovery => recovery.CodeHash).HasMaxLength(HashMaxLength);
        _ = builder.Property(recovery => recovery.PasskeyChallengeHash).HasMaxLength(HashMaxLength);
        _ = builder.Property(recovery => recovery.PendingPasskey).HasColumnType("jsonb");

        _ = builder.HasIndex(recovery => recovery.AccountId);
        _ = builder.HasIndex(recovery => recovery.ExpiresAt);

        _ = builder.HasOne<Account>().WithMany().HasForeignKey(recovery => recovery.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}