using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Organizations.Activity;

[OrganizationDatabase]
public sealed class OrganizationActivityConfiguration : IEntityTypeConfiguration<OrganizationActivity>
{
    public const int ActionMaxLength = 64;

    public const string SubjectIndexName = "IX_OrganizationActivities_SubjectId_OccurredAt";

    public void Configure(EntityTypeBuilder<OrganizationActivity> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(activity => activity.Id);
        _ = builder.Property(activity => activity.Id).ValueGeneratedNever();
        _ = builder.Property(activity => activity.Action).HasMaxLength(ActionMaxLength).IsRequired();

        _ = builder.HasIndex(activity => new { activity.SubjectId, activity.OccurredAt }, SubjectIndexName);
    }
}