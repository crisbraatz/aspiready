using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Accounts;

public sealed class AccountConfiguration : IEntityTypeConfiguration<Account>
{
    public const int NameMaxLength = 100;

    public const int LanguageMaxLength = 10;

    public const int AppearanceMaxLength = 16;

    public const int PhotoContentTypeMaxLength = 32;

    public const string NameIdIndexName = "IX_AspNetUsers_Name_Id";

    public void Configure(EntityTypeBuilder<Account> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.Property(account => account.Name).HasMaxLength(NameMaxLength).IsRequired();
        _ = builder.Property(account => account.Language).HasMaxLength(LanguageMaxLength).IsRequired();
        _ = builder.Property(account => account.Status).HasConversion<string>().HasMaxLength(32);
        _ = builder.Property(account => account.CreatedAt).IsRequired();
        _ = builder.Property(account => account.AdministrationVersion).HasDefaultValue(1);
        _ = builder.Property(account => account.Appearance).HasConversion<string>().HasMaxLength(AppearanceMaxLength).HasDefaultValue(AccountAppearance.System);
        _ = builder.Property(account => account.PhotoContentType).HasMaxLength(PhotoContentTypeMaxLength);
        _ = builder.Property(account => account.ProfileVersion).HasDefaultValue(1);

        _ = builder.HasIndex(account => new { account.Name, account.Id }, NameIdIndexName);
    }
}