using Microsoft.AspNetCore.Identity;

namespace Aspiready.Core.Features.Accounts.Grants.VerifyGrantPasskey;

public sealed record VerifyGrantPasskeyCommand(
    Guid AccountId,
    Guid GrantId,
    UserPasskeyInfo? Passkey,
    Guid? AssertedAccountId,
    string? ChallengeHash,
    string? ClientAddress);