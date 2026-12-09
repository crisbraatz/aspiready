namespace Aspiready.Api.Infrastructure.RateLimiting;

internal static class RateLimitPolicies
{
    public const string TokenExchange = "token-exchange";

    public const string Invitations = "invitations";

    public const string SignIn = "sign-in";

    public const string TotpVerification = "totp-verification";

    public const string Grants = "grants";

    public const string RecoveryRequests = "recovery-requests";

    public const string RecoveryEmail = "recovery-email";

    public const string RecoveryVerification = "recovery-verification";

    public const string RecoverySession = "recovery-session";

    public const string OrganizationCreation = "organization-creation";

    public const string OrganizationInvitations = "organization-invitations";

    public const string LogoUploads = "logo-uploads";

    public const string OrganizationChanges = "organization-changes";

    public const string MembershipChanges = "membership-changes";

    public const string PlatformChanges = "platform-changes";

    public const string OrganizationInvitationSending = "organization-invitation-sending";
}