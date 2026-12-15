namespace Aspiready.Core.Features.Accounts.Email.SendEmailChangedNotice;

public sealed record SendEmailChangedNoticeCommand(Guid ChangeId, DateTimeOffset OccurredAt);