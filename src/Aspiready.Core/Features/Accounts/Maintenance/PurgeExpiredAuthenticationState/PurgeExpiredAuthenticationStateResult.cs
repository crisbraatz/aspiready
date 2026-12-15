namespace Aspiready.Core.Features.Accounts.Maintenance.PurgeExpiredAuthenticationState;

public sealed record PurgeExpiredAuthenticationStateResult(int Sessions, int SignInChallenges, int PasskeyChallenges, int Grants, int TotpCodeUses, int PendingTotpKeys, int Recoveries, int EmailChanges);