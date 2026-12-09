namespace Aspiready.Core.Features.Platform.Accounts;

public sealed record PlatformAccountChangeResult(PlatformAccountChangeOutcome Outcome)
{
    public static PlatformAccountChangeResult Succeeded { get; } = new(PlatformAccountChangeOutcome.Succeeded);
}