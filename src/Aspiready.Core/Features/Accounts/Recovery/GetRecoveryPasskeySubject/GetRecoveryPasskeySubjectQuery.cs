namespace Aspiready.Core.Features.Accounts.Recovery.GetRecoveryPasskeySubject;

public sealed record GetRecoveryPasskeySubjectQuery(Guid RecoveryId, Guid StateVersion);