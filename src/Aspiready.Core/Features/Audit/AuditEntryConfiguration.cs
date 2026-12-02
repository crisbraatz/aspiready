using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Audit;

public sealed class AuditEntryConfiguration : IEntityTypeConfiguration<AuditEntry>
{
    public const int ActionMaxLength = 64;

    public void Configure(EntityTypeBuilder<AuditEntry> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(entry => entry.Id);
        _ = builder.Property(entry => entry.Id).ValueGeneratedNever();
        _ = builder.Property(entry => entry.Action).HasMaxLength(ActionMaxLength).IsRequired();

        _ = builder.HasIndex(entry => entry.OccurredAt);
    }
}