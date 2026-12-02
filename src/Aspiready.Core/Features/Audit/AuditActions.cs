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
}