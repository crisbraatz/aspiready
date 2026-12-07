namespace Aspiready.Core.Features.Accounts.Recovery.StartRecovery;

public sealed record StartRecoveryCommand(string? Email, string EmailHash, bool CodeDeliveryAllowed, Guid? PreviousRecoveryId);