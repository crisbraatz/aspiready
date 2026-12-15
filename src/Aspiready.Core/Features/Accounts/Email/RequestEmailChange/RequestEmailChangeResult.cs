namespace Aspiready.Core.Features.Accounts.Email.RequestEmailChange;

public sealed record RequestEmailChangeResult(RequestEmailChangeOutcome Outcome, DateTimeOffset ResendAvailableAt, DateTimeOffset ExpiresAt)
{
    public static RequestEmailChangeResult SameAddress { get; } = Refused(RequestEmailChangeOutcome.SameAddress);

    public static RequestEmailChangeResult NoticePending { get; } = Refused(RequestEmailChangeOutcome.NoticePending);

    public static RequestEmailChangeResult GrantInvalid { get; } = Refused(RequestEmailChangeOutcome.GrantInvalid);

    public static RequestEmailChangeResult Requested(DateTimeOffset resendAvailableAt, DateTimeOffset expiresAt)
    {
        return new RequestEmailChangeResult(RequestEmailChangeOutcome.Requested, resendAvailableAt, expiresAt);
    }

    private static RequestEmailChangeResult Refused(RequestEmailChangeOutcome outcome)
    {
        return new RequestEmailChangeResult(outcome, DateTimeOffset.MinValue, DateTimeOffset.MinValue);
    }
}