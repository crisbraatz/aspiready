namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public RateLimitPolicyOptions TokenExchange { get; set; } = new();

    public RateLimitPolicyOptions Invitations { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions SignIn { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions SignInOptions { get; set; } = new() { PermitLimit = 120 };

    public RateLimitPolicyOptions TotpVerification { get; set; } = new();

    public RateLimitPolicyOptions Grants { get; set; } = new() { PermitLimit = 20 };

    public RateLimitPolicyOptions RecoveryRequests { get; set; } = new();

    public RateLimitPolicyOptions RecoveryEmail { get; set; } = new() { PermitLimit = 3, Window = TimeSpan.FromHours(1) };

    public RateLimitPolicyOptions RecoveryVerification { get; set; } = new();

    public RateLimitPolicyOptions RecoverySession { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions OrganizationCreation { get; set; } = new() { Window = TimeSpan.FromHours(1) };

    public RateLimitPolicyOptions OrganizationInvitations { get; set; } = new();

    public RateLimitPolicyOptions LogoUploads { get; set; } = new() { PermitLimit = 20 };

    public RateLimitPolicyOptions OrganizationChanges { get; set; } = new() { PermitLimit = 20 };

    public RateLimitPolicyOptions MembershipChanges { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions PlatformChanges { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions OrganizationInvitationSending { get; set; } = new() { PermitLimit = 50, Window = TimeSpan.FromHours(1) };

    public RateLimitPolicyOptions ProfileChanges { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions PhotoUploads { get; set; } = new() { PermitLimit = 20 };

    public RateLimitPolicyOptions EmailChangeRequests { get; set; } = new() { PermitLimit = 5, Window = TimeSpan.FromHours(1) };

    public RateLimitPolicyOptions EmailChangeEmail { get; set; } = new() { PermitLimit = 3, Window = TimeSpan.FromHours(1) };

    public RateLimitPolicyOptions EmailChangeVerification { get; set; } = new() { PermitLimit = 10 };

    public RateLimitPolicyOptions AccountDeletion { get; set; } = new() { PermitLimit = 5 };

    public RateLimitPolicyOptions NoteChanges { get; set; } = new() { PermitLimit = 60 };

    public GeneralRateLimitOptions General { get; set; } = new();

    public TimeSpan CommandTimeout { get; set; } = TimeSpan.FromMilliseconds(500);

    public RateLimitPolicyOptions For(string policy)
    {
        return policy switch
        {
            RateLimitPolicies.TokenExchange => TokenExchange,
            RateLimitPolicies.Invitations => Invitations,
            RateLimitPolicies.SignIn => SignIn,
            RateLimitPolicies.SignInOptions => SignInOptions,
            RateLimitPolicies.TotpVerification => TotpVerification,
            RateLimitPolicies.Grants => Grants,
            RateLimitPolicies.RecoveryRequests => RecoveryRequests,
            RateLimitPolicies.RecoveryEmail => RecoveryEmail,
            RateLimitPolicies.RecoveryVerification => RecoveryVerification,
            RateLimitPolicies.RecoverySession => RecoverySession,
            RateLimitPolicies.OrganizationCreation => OrganizationCreation,
            RateLimitPolicies.OrganizationInvitations => OrganizationInvitations,
            RateLimitPolicies.LogoUploads => LogoUploads,
            RateLimitPolicies.OrganizationChanges => OrganizationChanges,
            RateLimitPolicies.MembershipChanges => MembershipChanges,
            RateLimitPolicies.PlatformChanges => PlatformChanges,
            RateLimitPolicies.OrganizationInvitationSending => OrganizationInvitationSending,
            RateLimitPolicies.ProfileChanges => ProfileChanges,
            RateLimitPolicies.PhotoUploads => PhotoUploads,
            RateLimitPolicies.EmailChangeRequests => EmailChangeRequests,
            RateLimitPolicies.EmailChangeEmail => EmailChangeEmail,
            RateLimitPolicies.EmailChangeVerification => EmailChangeVerification,
            RateLimitPolicies.AccountDeletion => AccountDeletion,
            RateLimitPolicies.NoteChanges => NoteChanges,
            _ => throw new ArgumentOutOfRangeException(nameof(policy), "Unknown rate limit policy."),
        };
    }
}