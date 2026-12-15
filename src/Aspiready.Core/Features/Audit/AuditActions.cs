namespace Aspiready.Core.Features.Audit;

public static class AuditActions
{
    public const string BootstrapCompleted = "BootstrapCompleted";

    public const string InvitationPrepared = "InvitationPrepared";

    public const string InvitationSent = "InvitationSent";

    public const string InvitationAccepted = "InvitationAccepted";

    public const string RecoveryKeyAcknowledged = "RecoveryKeyAcknowledged";

    public const string SignedIn = "SignedIn";

    public const string SignedOut = "SignedOut";

    public const string SessionEnded = "SessionEnded";

    public const string OtherSessionsEnded = "OtherSessionsEnded";

    public const string SensitiveOperationGranted = "SensitiveOperationGranted";

    public const string TotpEnabled = "TotpEnabled";

    public const string TotpDisabled = "TotpDisabled";

    public const string RecoveryCodeSent = "RecoveryCodeSent";

    public const string RecoveryProofAccepted = "RecoveryProofAccepted";

    public const string AccountRecovered = "AccountRecovered";

    public const string RecoveryKeyRegenerated = "RecoveryKeyRegenerated";

    public const string OrganizationCreated = "OrganizationCreated";

    public const string OrganizationDatabaseProvisioned = "OrganizationDatabaseProvisioned";

    public const string OrganizationConfigured = "OrganizationConfigured";

    public const string OrganizationRenamed = "OrganizationRenamed";

    public const string OrganizationLogoChanged = "OrganizationLogoChanged";

    public const string OrganizationLogoRemoved = "OrganizationLogoRemoved";

    public const string InvitationResent = "InvitationResent";

    public const string InvitationRevoked = "InvitationRevoked";

    public const string InvitationRecipientChanged = "InvitationRecipientChanged";

    public const string MembershipGranted = "MembershipGranted";

    public const string MemberInvited = "MemberInvited";

    public const string MembershipRoleChanged = "MembershipRoleChanged";

    public const string MembershipBlocked = "MembershipBlocked";

    public const string MembershipUnblocked = "MembershipUnblocked";

    public const string MembershipRemoved = "MembershipRemoved";

    public const string MembershipRestored = "MembershipRestored";

    public const string AccountBlocked = "AccountBlocked";

    public const string AccountUnblocked = "AccountUnblocked";

    public const string PlatformAdministratorGranted = "PlatformAdministratorGranted";

    public const string PlatformAdministratorRevoked = "PlatformAdministratorRevoked";

    public const string OrganizationSuspended = "OrganizationSuspended";

    public const string OrganizationReactivated = "OrganizationReactivated";

    public const string AccountRenamed = "AccountRenamed";

    public const string AccountPhotoChanged = "AccountPhotoChanged";

    public const string AccountPhotoRemoved = "AccountPhotoRemoved";

    public const string AccountLanguageChanged = "AccountLanguageChanged";

    public const string AccountAppearanceChanged = "AccountAppearanceChanged";

    public const string EmailChangeRequested = "EmailChangeRequested";

    public const string EmailChangeCodeSent = "EmailChangeCodeSent";

    public const string AccountEmailChanged = "AccountEmailChanged";

    public const string AccountDeleted = "AccountDeleted";
}