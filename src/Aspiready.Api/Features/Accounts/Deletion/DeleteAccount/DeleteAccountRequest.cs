namespace Aspiready.Api.Features.Accounts.Deletion.DeleteAccount;

/// <summary>
/// The proof that the person is present and wants this account deleted.
/// </summary>
/// <param name="GrantId">The grant of the <c>account.delete</c> ceremony.</param>
/// <param name="Email">The e-mail address of the account, typed by the person. The match ignores letter case.</param>
internal sealed record DeleteAccountRequest(Guid? GrantId, string? Email);