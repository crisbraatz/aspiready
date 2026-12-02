namespace Aspiready.Core.Features.Accounts.Passkeys;

public sealed class PasskeyChallenge
{
    public string ChallengeHash { get; set; } = string.Empty;

    public PasskeyChallengeKind Kind { get; set; }

    public Guid? GrantId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset ExpiresAt { get; set; }
}