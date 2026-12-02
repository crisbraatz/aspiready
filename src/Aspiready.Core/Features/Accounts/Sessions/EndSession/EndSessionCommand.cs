namespace Aspiready.Core.Features.Accounts.Sessions.EndSession;

public sealed record EndSessionCommand(Guid AccountId, Guid SessionId, string? ClientAddress);