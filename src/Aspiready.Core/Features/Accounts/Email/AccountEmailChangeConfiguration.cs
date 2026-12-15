using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Accounts.Email;

public sealed class AccountEmailChangeConfiguration : IEntityTypeConfiguration<AccountEmailChange>
{
    public const int EmailMaxLength = 256;

    public const int HashMaxLength = 64;

    public const int StateMaxLength = 16;

    public void Configure(EntityTypeBuilder<AccountEmailChange> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(change => change.Id);
        _ = builder.Property(change => change.Id).ValueGeneratedNever();
        _ = builder.Property(change => change.NewEmail).HasMaxLength(EmailMaxLength).IsRequired();
        _ = builder.Property(change => change.NormalizedNewEmail).HasMaxLength(EmailMaxLength).IsRequired();
        _ = builder.Property(change => change.State).HasConversion<string>().HasMaxLength(StateMaxLength);
        _ = builder.Property(change => change.CodeHash).HasMaxLength(HashMaxLength);
        _ = builder.Property(change => change.PreviousEmail).HasMaxLength(EmailMaxLength);
        _ = builder.Property(change => change.Language).HasMaxLength(AccountConfiguration.LanguageMaxLength).IsRequired();

        _ = builder.HasIndex(change => change.AccountId).IsUnique();
        _ = builder.HasIndex(change => change.ExpiresAt);

        _ = builder.HasOne<Account>().WithMany().HasForeignKey(change => change.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}