using Aspiready.Core.Features.Accounts;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Aspiready.Core.Features.Platform;

public sealed class PlatformAdministratorConfiguration : IEntityTypeConfiguration<PlatformAdministrator>
{
    public void Configure(EntityTypeBuilder<PlatformAdministrator> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        _ = builder.HasKey(administrator => administrator.AccountId);
        _ = builder.Property(administrator => administrator.AccountId).ValueGeneratedNever();

        _ = builder.HasOne<Account>().WithOne().HasForeignKey<PlatformAdministrator>(administrator => administrator.AccountId).OnDelete(DeleteBehavior.Restrict);
    }
}