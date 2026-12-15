namespace Aspiready.Core.Features.Accounts.Deletion.GetAccountDeletion;

public sealed record GetAccountDeletionResult(GetAccountDeletionOutcome Outcome, IReadOnlyList<AccountDeletionBlocker> Blockers)
{
    public static GetAccountDeletionResult NotFound { get; } = new(GetAccountDeletionOutcome.AccountNotFound, []);
}