namespace Aspiready.Core.Features.Accounts.Email.SendEmailChangeCode;

public sealed record SendEmailChangeCodeCommand(Guid ChangeId, DateTimeOffset RequestedAt);