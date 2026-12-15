using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Core.Features.Accounts.Email.CancelEmailChange;

public static class CancelEmailChangeHandler
{
    public static async Task HandleAsync(CancelEmailChangeCommand command, PlatformDbContext platform, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);

        _ = await platform.AccountEmailChanges
            .Where(change => change.AccountId == command.AccountId && change.State == EmailChangeState.CodePending)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}