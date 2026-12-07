using Microsoft.AspNetCore.Identity;

namespace Aspiready.Core.Features.Accounts.Recovery.RegisterRecoveryPasskey;

public sealed record RegisterRecoveryPasskeyCommand(Guid RecoveryId, Guid StateVersion, Guid AccountId, string ChallengeHash, UserPasskeyInfo Passkey);