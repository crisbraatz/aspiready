namespace Aspiready.Api.Infrastructure.RateLimiting;

internal static class RateLimitPolicies
{
    public const string TokenExchange = "token-exchange";

    public const string Invitations = "invitations";

    public const string SignIn = "sign-in";

    public const string TotpVerification = "totp-verification";

    public const string Grants = "grants";
}