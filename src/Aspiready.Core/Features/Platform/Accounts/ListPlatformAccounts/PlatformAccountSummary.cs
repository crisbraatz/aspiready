using Aspiready.Core.Features.Accounts;

namespace Aspiready.Core.Features.Platform.Accounts.ListPlatformAccounts;

public sealed record PlatformAccountSummary(Guid AccountId, string Name, string Email, AccountStatus Status, DateTimeOffset CreatedAt, DateTimeOffset? LastAccessAt, Guid? PhotoVersion);