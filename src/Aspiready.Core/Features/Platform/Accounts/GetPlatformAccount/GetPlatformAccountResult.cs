namespace Aspiready.Core.Features.Platform.Accounts.GetPlatformAccount;

public sealed record GetPlatformAccountResult(PlatformAccountQueryOutcome Outcome, PlatformAccountDetail? Detail)
{
    public static GetPlatformAccountResult Forbidden { get; } = new(PlatformAccountQueryOutcome.NotPlatformAdministrator, Detail: null);

    public static GetPlatformAccountResult NotFound { get; } = new(PlatformAccountQueryOutcome.NotFound, Detail: null);
}