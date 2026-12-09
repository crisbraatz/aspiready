using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Organizations;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Invitations;

public sealed class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public const int EmailMaxLength = 256;

    public const string OrganizationIndexName = "IX_Invitations_OrganizationId";

    public const string PendingOrganizationIndexName = "IX_Invitations_PendingOrganization";

    public const string PendingMemberIndexName = "IX_Invitations_PendingMember";

    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(invitation => invitation.Id);
        _ = builder.Property(invitation => invitation.Id).ValueGeneratedNever();
        _ = builder.Property(invitation => invitation.Kind).HasConversion<string>().HasMaxLength(32);
        _ = builder.Property(invitation => invitation.Email).HasMaxLength(EmailMaxLength).IsRequired();
        _ = builder.Property(invitation => invitation.NormalizedEmail).HasMaxLength(EmailMaxLength).IsRequired();
        _ = builder.Property(invitation => invitation.OrganizationRole).HasConversion<string>().HasMaxLength(32);
        _ = builder.Property(invitation => invitation.State).HasConversion<string>().HasMaxLength(32);
        _ = builder.Property(invitation => invitation.Language).HasMaxLength(AccountConfiguration.LanguageMaxLength).IsRequired();
        _ = builder.Property(invitation => invitation.Version).IsRowVersion();

        _ = builder.HasIndex(invitation => invitation.TokenHash).IsUnique();
        _ = builder.HasIndex(invitation => invitation.Kind)
            .IsUnique()
            .HasFilter($"\"Kind\" = '{nameof(InvitationKind.Installer)}' AND \"State\" = '{nameof(InvitationState.Pending)}'")
            .HasDatabaseName("IX_Invitations_PendingInstaller");

        _ = builder.HasIndex(invitation => invitation.OrganizationId, OrganizationIndexName);
        _ = builder.HasIndex(invitation => invitation.OrganizationId, PendingOrganizationIndexName)
            .IsUnique()
            .HasFilter($"\"Kind\" = '{nameof(InvitationKind.Organization)}' AND \"State\" = '{nameof(InvitationState.Pending)}'");
        _ = builder.HasIndex(invitation => new { invitation.OrganizationId, invitation.NormalizedEmail }, PendingMemberIndexName)
            .IsUnique()
            .HasFilter($"\"Kind\" = '{nameof(InvitationKind.Member)}' AND \"State\" = '{nameof(InvitationState.Pending)}'");

        _ = builder.HasOne<Organization>().WithMany().HasForeignKey(invitation => invitation.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        _ = builder.HasOne<Account>().WithMany().HasForeignKey(invitation => invitation.AcceptedByAccountId).OnDelete(DeleteBehavior.Restrict);
    }
}