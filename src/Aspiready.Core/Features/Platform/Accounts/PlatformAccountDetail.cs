using Aspiready.Core.Features.Accounts;

namespace Aspiready.Core.Features.Platform.Accounts;

public sealed record PlatformAccountDetail(
    Guid AccountId,
    string Name,
    string Email,
    AccountStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? LastAccessAt,
    bool IsPlatformAdministrator,
    int ActiveSessionCount,
    bool IsSelf,
    int Version,
    Guid? PhotoVersion);