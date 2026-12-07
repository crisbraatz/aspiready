namespace Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;

public sealed record RecoveryCodeDelivery(AccountRecovery Recovery, Account Account);