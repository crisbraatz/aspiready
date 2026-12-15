namespace Aspiready.Core.Features.Accounts.Email.CheckEmailChangeGrant;

public sealed record CheckEmailChangeGrantQuery(Guid AccountId, Guid GrantId);