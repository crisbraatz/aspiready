namespace Aspiready.Core.Features.Accounts.Sessions.SignOut;

public sealed record SignOutCommand(Guid AccountId, Guid SessionId, string? ClientAddress);