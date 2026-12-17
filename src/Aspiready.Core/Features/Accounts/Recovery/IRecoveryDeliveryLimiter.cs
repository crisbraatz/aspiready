namespace Aspiready.Core.Features.Accounts.Recovery;

public interface IRecoveryDeliveryLimiter
{
    Task<RecoveryDeliveryDecision> DecideAsync(string emailHash, CancellationToken cancellationToken);
}