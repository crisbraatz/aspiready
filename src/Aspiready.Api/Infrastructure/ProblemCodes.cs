namespace Aspiready.Api.Infrastructure;

internal static class ProblemCodes
{
    public const string InvitationInvalid = "invitation.invalid";

    public const string InvitationExpired = "invitation.expired";

    public const string InvitationPasskeyFailed = "invitation.passkeyFailed";

    public const string AntiforgeryInvalid = "antiforgery.invalid";

    public const string RateLimitExceeded = "rateLimit.exceeded";

    public const string RateLimitUnavailable = "rateLimit.unavailable";

    public const string AuthenticationRequired = "authentication.required";

    public const string Validation = "validation.failed";
}