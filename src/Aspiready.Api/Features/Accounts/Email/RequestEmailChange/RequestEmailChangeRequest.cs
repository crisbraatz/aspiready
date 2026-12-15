namespace Aspiready.Api.Features.Accounts.Email.RequestEmailChange;

/// <summary>
/// The new e-mail address and the grant that proves the person is present.
/// </summary>
/// <param name="GrantId">The grant of the <c>email.change</c> ceremony.</param>
/// <param name="Email">A valid e-mail address of at most 256 characters, different from the current one.</param>
internal sealed record RequestEmailChangeRequest(Guid? GrantId, string? Email);