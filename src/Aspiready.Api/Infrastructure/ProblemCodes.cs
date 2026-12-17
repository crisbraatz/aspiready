namespace Aspiready.Api.Infrastructure;

internal static class ProblemCodes
{
    public const string InvitationInvalid = "invitation.invalid";

    public const string InvitationExpired = "invitation.expired";

    public const string InvitationWrongAccount = "invitation.wrongAccount";

    public const string InvitationPasskeyFailed = "invitation.passkeyFailed";

    public const string SignInFailed = "signIn.failed";

    public const string SignInChallengeInvalid = "signIn.challengeInvalid";

    public const string TotpCodeInvalid = "totp.codeInvalid";

    public const string TotpCodeFormat = "totp.code.format";

    public const string TotpAlreadyEnabled = "totp.alreadyEnabled";

    public const string TotpNotEnabled = "totp.notEnabled";

    public const string GrantRequired = "grant.required";

    public const string GrantInvalid = "grant.invalid";

    public const string GrantCeremonyFailed = "grant.ceremonyFailed";

    public const string SessionNotFound = "session.notFound";

    public const string AntiforgeryInvalid = "antiforgery.invalid";

    public const string RecoveryInvalid = "recovery.invalid";

    public const string RecoveryEmailFormat = "recovery.email.format";

    public const string RecoveryResendTooSoon = "recovery.resendTooSoon";

    public const string RecoveryProofInvalid = "recovery.proofInvalid";

    public const string RecoveryAttemptsExhausted = "recovery.attemptsExhausted";

    public const string RecoveryCodeFormat = "recovery.code.format";

    public const string RecoveryKeyFormat = "recovery.key.format";

    public const string RecoveryPasskeyFailed = "recovery.passkeyFailed";

    public const string RecoveryTotpNotRequired = "recovery.totpNotRequired";

    public const string RecoveryIncomplete = "recovery.incomplete";

    public const string OrganizationNameTaken = "organization.name.taken";

    public const string OrganizationNotFound = "organization.notFound";

    public const string OrganizationPreparing = "organization.preparing";

    public const string OrganizationAlreadyConfigured = "organization.alreadyConfigured";

    public const string OrganizationVersionMismatch = "organization.versionMismatch";

    public const string OrganizationLogoTooLarge = "organization.logo.tooLarge";

    public const string OrganizationLogoUnsupported = "organization.logo.unsupported";

    public const string StorageUnavailable = "storage.unavailable";

    public const string InvitationNotPending = "invitation.notPending";

    public const string InvitationChanged = "invitation.changed";

    public const string OrganizationMultipleNotAllowed = "organization.multipleNotAllowed";

    public const string MembershipNotFound = "membership.notFound";

    public const string MembershipAlreadyMember = "membership.alreadyMember";

    public const string MembershipSelf = "membership.self";

    public const string MembershipLastAdministrator = "membership.lastAdministrator";

    public const string MembershipVersionMismatch = "membership.versionMismatch";

    public const string InvitationAlreadyPending = "invitation.alreadyPending";

    public const string InvitationNotFound = "invitation.notFound";

    public const string InvitationRoleInvalid = "invitation.role.invalid";

    public const string AccountNotFound = "account.notFound";

    public const string AccountSelf = "account.self";

    public const string AccountLastPlatformAdministrator = "account.lastPlatformAdministrator";

    public const string AccountVersionMismatch = "account.versionMismatch";

    public const string AccountPhotoTooLarge = "account.photo.tooLarge";

    public const string AccountPhotoUnsupported = "account.photo.unsupported";

    public const string EmailChangeEmailFormat = "emailChange.email.format";

    public const string EmailChangeSameAddress = "emailChange.sameAddress";

    public const string EmailChangeNotPending = "emailChange.notPending";

    public const string EmailChangeCodeInvalid = "emailChange.codeInvalid";

    public const string EmailChangeUnavailable = "emailChange.unavailable";

    public const string AccountDeletionBlocked = "account.deletion.blocked";

    public const string AccountDeletionEmailMismatch = "account.deletion.emailMismatch";

    public const string PlatformSearchTooLong = "platform.search.tooLong";

    public const string OrganizationNotActive = "organization.notActive";

    public const string OrganizationNotSuspended = "organization.notSuspended";

    public const string OrganizationUnavailable = "organization.unavailable";

    public const string NoteNotFound = "note.notFound";

    public const string NoteVersionMismatch = "note.versionMismatch";

    public const string RateLimitExceeded = "rateLimit.exceeded";

    public const string RateLimitGeneral = "rateLimit.general";

    public const string RateLimitUnavailable = "rateLimit.unavailable";

    public const string Forbidden = "authorization.forbidden";

    public const string AuthenticationRequired = "authentication.required";

    public const string Validation = "validation.failed";
}