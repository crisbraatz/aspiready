using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Notes;

[OrganizationDatabase]
public sealed class NoteConfiguration : IEntityTypeConfiguration<Note>
{
    public const int TitleMaxLength = 120;

    public const int BodyMaxLength = 4000;

    public const string EditedIndexName = "IX_Notes_EditedAt_Id";

    public void Configure(EntityTypeBuilder<Note> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(note => note.Id);
        _ = builder.Property(note => note.Id).ValueGeneratedNever();
        _ = builder.Property(note => note.Title).HasMaxLength(TitleMaxLength).IsRequired();
        _ = builder.Property(note => note.Body).HasMaxLength(BodyMaxLength).IsRequired();
        _ = builder.Property(note => note.Version).IsRowVersion();

        _ = builder.HasIndex(note => new { note.EditedAt, note.Id }, EditedIndexName).IsDescending(true, true);
    }
}