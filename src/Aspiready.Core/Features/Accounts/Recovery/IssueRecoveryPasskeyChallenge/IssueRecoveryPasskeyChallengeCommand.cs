namespace Aspiready.Core.Features.Accounts.Recovery.IssueRecoveryPasskeyChallenge;

public sealed record IssueRecoveryPasskeyChallengeCommand(Guid RecoveryId, Guid StateVersion, string ChallengeHash);