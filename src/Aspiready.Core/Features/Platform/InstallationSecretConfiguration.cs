using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Platform;

public sealed class InstallationSecretConfiguration : IEntityTypeConfiguration<InstallationSecret>
{
    public void Configure(EntityTypeBuilder<InstallationSecret> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(secret => secret.Id);
        _ = builder.Property(secret => secret.Id).ValueGeneratedNever();
        _ = builder.Property(secret => secret.Key).IsRequired();
        _ = builder.ToTable(table => table.HasCheckConstraint("CK_InstallationSecrets_SingleRow", $"\"Id\" = {InstallationSecret.SingleRowId}"));
    }
}