using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Accounts.Sessions;

public sealed class DeviceSessionConfiguration : IEntityTypeConfiguration<DeviceSession>
{
    public const int TokenHashMaxLength = 64;

    public const int DescriptionMaxLength = 32;

    public void Configure(EntityTypeBuilder<DeviceSession> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(session => session.Id);
        _ = builder.Property(session => session.Id).ValueGeneratedNever();
        _ = builder.Property(session => session.TokenHash).HasMaxLength(TokenHashMaxLength).IsRequired();
        _ = builder.Property(session => session.Browser).HasMaxLength(DescriptionMaxLength).IsRequired();
        _ = builder.Property(session => session.OperatingSystem).HasMaxLength(DescriptionMaxLength).IsRequired();

        _ = builder.HasIndex(session => session.TokenHash).IsUnique();
        _ = builder.HasIndex(session => session.AccountId);

        _ = builder.HasOne<Account>().WithMany().HasForeignKey(session => session.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}