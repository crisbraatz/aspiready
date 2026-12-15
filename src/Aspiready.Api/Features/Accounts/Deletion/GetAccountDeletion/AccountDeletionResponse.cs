namespace Aspiready.Api.Features.Accounts.Deletion.GetAccountDeletion;

/// <summary>
/// What currently stops the signed-in account from being deleted.
/// </summary>
/// <param name="Blockers">The blockers. Empty when the account can be deleted.</param>
internal sealed record AccountDeletionResponse(IReadOnlyList<DeletionBlockerResponse> Blockers);