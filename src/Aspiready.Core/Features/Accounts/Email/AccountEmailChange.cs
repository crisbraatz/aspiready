namespace Aspiready.Core.Features.Accounts.Email;

public sealed class AccountEmailChange
{
    public const int MaxFailedAttempts = 5;

    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(15);

    public static readonly TimeSpan ResendInterval = TimeSpan.FromSeconds(60);

    public static readonly TimeSpan NoticeRetention = TimeSpan.FromHours(2);

    public static bool CanResend(DateTimeOffset requestedAt, DateTimeOffset now)
    {
        return requestedAt + ResendInterval <= now;
    }

    public static int SecondsUntilResend(DateTimeOffset requestedAt, DateTimeOffset now)
    {
        return Math.Max(1, (int)Math.Ceiling((requestedAt + ResendInterval - now).TotalSeconds));
    }

    public Guid Id { get; set; }

    public Guid AccountId { get; set; }

    public string NewEmail { get; set; } = string.Empty;

    public string NormalizedNewEmail { get; set; } = string.Empty;

    public bool AddressInUse { get; set; }

    public EmailChangeState State { get; set; }

    public string? CodeHash { get; set; }

    public DateTimeOffset CodeRequestedAt { get; set; }

    public DateTimeOffset? CodeIssuedAt { get; set; }

    public int FailedAttempts { get; set; }

    public string? PreviousEmail { get; set; }

    public string Language { get; set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}