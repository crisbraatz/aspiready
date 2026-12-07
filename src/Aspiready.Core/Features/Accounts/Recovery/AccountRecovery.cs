namespace Aspiready.Core.Features.Accounts.Recovery;

public sealed class AccountRecovery
{
    public const int MaxFailedAttempts = 5;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(60);

    public static bool CanResend(DateTimeOffset requestedAt, DateTimeOffset now)
    {
        return requestedAt + ResendInterval <= now;
    }

    public static int SecondsUntilResend(DateTimeOffset requestedAt, DateTimeOffset now)
    {
        return Math.Max(1, (int)Math.Ceiling((requestedAt + ResendInterval - now).TotalSeconds));
    }

    public Guid Id { get; set; }

    public Guid? AccountId { get; set; }

    public string EmailHash { get; set; } = string.Empty;

    public RecoveryStage Stage { get; set; }

    public Guid StateVersion { get; set; }

    public string? CodeHash { get; set; }

    public DateTimeOffset CodeRequestedAt { get; set; }

    public DateTimeOffset? CodeIssuedAt { get; set; }

    public int FailedAttempts { get; set; }

    public bool TotpRequired { get; set; }

    public string? PasskeyChallengeHash { get; set; }

    public string? PendingPasskey { get; set; }

    public string? PendingTotpKey { get; set; }

    public int TotpFailedAttempts { get; set; }

    public DateTimeOffset? TotpConfirmedAt { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}