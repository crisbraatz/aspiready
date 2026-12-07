namespace Aspiready.Api.Features.Accounts.Recovery;

internal sealed record RecoveryCookieState(Guid RecoveryId, Guid StateVersion, DateTimeOffset ExpiresAt);