using Aspiready.Core.Features.Accounts.Grants;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Accounts.Passkeys;

public sealed class PasskeyChallengeConfiguration : IEntityTypeConfiguration<PasskeyChallenge>
{
    public const int ChallengeHashMaxLength = 64;

    public void Configure(EntityTypeBuilder<PasskeyChallenge> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(challenge => challenge.ChallengeHash);
        _ = builder.Property(challenge => challenge.ChallengeHash).HasMaxLength(ChallengeHashMaxLength);
        _ = builder.Property(challenge => challenge.Kind).HasConversion<string>().HasMaxLength(16);

        _ = builder.HasIndex(challenge => challenge.ExpiresAt);

        _ = builder.HasOne<SensitiveOperationGrant>().WithMany().HasForeignKey(challenge => challenge.GrantId).OnDelete(DeleteBehavior.Cascade);
    }
}