namespace Aspiready.Core.Features.Accounts.Totp;

public sealed class TotpCodeUse
{
    public Guid AccountId { get; set; }

    public string CodeHash { get; set; } = string.Empty;

    public DateTimeOffset UsedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}