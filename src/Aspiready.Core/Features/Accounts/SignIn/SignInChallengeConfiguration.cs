using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Accounts.SignIn;

public sealed class SignInChallengeConfiguration : IEntityTypeConfiguration<SignInChallenge>
{
    public void Configure(EntityTypeBuilder<SignInChallenge> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(challenge => challenge.Id);
        _ = builder.Property(challenge => challenge.Id).ValueGeneratedNever();

        _ = builder.HasIndex(challenge => challenge.ExpiresAt);

        _ = builder.HasOne<Account>().WithMany().HasForeignKey(challenge => challenge.AccountId).OnDelete(DeleteBehavior.Cascade);
    }
}