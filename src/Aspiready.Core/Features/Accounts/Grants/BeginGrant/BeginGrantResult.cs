namespace Aspiready.Core.Features.Accounts.Grants.BeginGrant;

public sealed record BeginGrantResult(BeginGrantOutcome Outcome, Guid? GrantId)
{
    public static BeginGrantResult AlreadyEnabled { get; } = new(BeginGrantOutcome.AlreadyEnabled, GrantId: null);

    public static BeginGrantResult NotEnabled { get; } = new(BeginGrantOutcome.NotEnabled, GrantId: null);

    public static BeginGrantResult Forbidden { get; } = new(BeginGrantOutcome.Forbidden, GrantId: null);

    public static BeginGrantResult AccountNotFound { get; } = new(BeginGrantOutcome.AccountNotFound, GrantId: null);
}