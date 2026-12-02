namespace Aspiready.Api.Infrastructure.RateLimiting;

internal sealed class RateLimitingOptions
{
    public const string SectionName = "RateLimiting";

    public RateLimitPolicyOptions TokenExchange { get; set; } = new();

    public RateLimitPolicyOptions Invitations { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions SignIn { get; set; } = new() { PermitLimit = 30 };

    public RateLimitPolicyOptions TotpVerification { get; set; } = new();

    public RateLimitPolicyOptions Grants { get; set; } = new() { PermitLimit = 20 };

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
            _ => throw new ArgumentOutOfRangeException(nameof(policy), "Unknown rate limit policy."),
        };
    }
}