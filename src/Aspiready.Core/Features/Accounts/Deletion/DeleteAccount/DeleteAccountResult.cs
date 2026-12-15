namespace Aspiready.Core.Features.Accounts.Deletion.DeleteAccount;

public sealed record DeleteAccountResult(DeleteAccountOutcome Outcome, IReadOnlyList<AccountDeletionBlocker> Blockers)
{
    public static DeleteAccountResult Deleted { get; } = new(DeleteAccountOutcome.Deleted, []);

    public static DeleteAccountResult Refused(DeleteAccountOutcome outcome)
    {
        return new DeleteAccountResult(outcome, []);
    }

    public static DeleteAccountResult BlockedBy(IReadOnlyList<AccountDeletionBlocker> blockers)
    {
        return new DeleteAccountResult(DeleteAccountOutcome.Blocked, blockers);
    }
}