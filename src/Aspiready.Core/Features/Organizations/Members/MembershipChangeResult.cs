namespace Aspiready.Core.Features.Organizations.Members;

public sealed record MembershipChangeResult(MembershipChangeOutcome Outcome)
{
    public static MembershipChangeResult Succeeded { get; } = new(MembershipChangeOutcome.Succeeded);
}