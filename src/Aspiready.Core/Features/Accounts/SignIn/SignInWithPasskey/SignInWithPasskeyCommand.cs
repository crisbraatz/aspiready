using Microsoft.AspNetCore.Identity;

namespace Aspiready.Core.Features.Accounts.SignIn.SignInWithPasskey;

public sealed record SignInWithPasskeyCommand(
    Guid AccountId,
    UserPasskeyInfo Passkey,
    string ChallengeHash,
    string? ClientAddress,
    string? UserAgent,
    string? PreviousSessionTokenHash);