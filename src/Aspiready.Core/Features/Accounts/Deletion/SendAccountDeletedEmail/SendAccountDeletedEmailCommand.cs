namespace Aspiready.Core.Features.Accounts.Deletion.SendAccountDeletedEmail;

public sealed record SendAccountDeletedEmailCommand(Guid AccountId, string Address, string Language, DateTimeOffset OccurredAt);