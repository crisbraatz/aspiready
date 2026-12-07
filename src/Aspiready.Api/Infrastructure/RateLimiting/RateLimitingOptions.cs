namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public RateLimitPolicyOptions TokenExchange { get; set; } = new();

    public RateLimitPolicyOptions Invitations { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions SignIn { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions TotpVerification { get; set; } = new();

    public RateLimitPolicyOptions Grants { get; set; } = new() { PermitLimit = 20 };

    public RateLimitPolicyOptions RecoveryRequests { get; set; } = new();

    public RateLimitPolicyOptions RecoveryEmail { get; set; } = new() { PermitLimit = 3, Window = TimeSpan.FromHours(1) };

    public RateLimitPolicyOptions RecoveryVerification { get; set; } = new();

    public RateLimitPolicyOptions RecoverySession { get; set; } = new() { PermitLimit = 30 };

    public TimeSpan CommandTimeout { get; set; } = TimeSpan.FromMilliseconds(500);

    public RateLimitPolicyOptions For(string policy)
    {
        return policy switch
        {
            RateLimitPolicies.TokenExchange => TokenExchange,
            RateLimitPolicies.Invitations => Invitations,
            RateLimitPolicies.SignIn => SignIn,
            RateLimitPolicies.TotpVerification => TotpVerification,
            RateLimitPolicies.Grants => Grants,
            RateLimitPolicies.RecoveryRequests => RecoveryRequests,
            RateLimitPolicies.RecoveryEmail => RecoveryEmail,
            RateLimitPolicies.RecoveryVerification => RecoveryVerification,
            RateLimitPolicies.RecoverySession => RecoverySession,
            _ => throw new ArgumentOutOfRangeException(nameof(policy), "Unknown rate limit policy."),
        };
    }
}