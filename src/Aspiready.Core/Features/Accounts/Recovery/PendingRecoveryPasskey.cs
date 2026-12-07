using System.Buffers.Text;

using Microsoft.AspNetCore.Identity;

namespace Aspiready.Core.Features.Accounts.Recovery;

public sealed record PendingRecoveryPasskey(
    string CredentialId,
    string PublicKey,
    DateTimeOffset CreatedAt,
    uint SignCount,
    IReadOnlyList<string> Transports,
    bool IsUserVerified,
    bool IsBackupEligible,
    bool IsBackedUp,
    string AttestationObject,
    string ClientDataJson)
{
    public static PendingRecoveryPasskey From(UserPasskeyInfo passkey)
    {
        ArgumentNullException.ThrowIfNull(passkey);

        return new PendingRecoveryPasskey(
            Base64Url.EncodeToString(passkey.CredentialId),
            Base64Url.EncodeToString(passkey.PublicKey),
            passkey.CreatedAt,
            passkey.SignCount,
            passkey.Transports ?? [],
            passkey.IsUserVerified,
            passkey.IsBackupEligible,
            passkey.IsBackedUp,
            Base64Url.EncodeToString(passkey.AttestationObject),
            Base64Url.EncodeToString(passkey.ClientDataJson));
    }

    public UserPasskeyInfo ToPasskeyInfo()
    {
        return new UserPasskeyInfo(
            Base64Url.DecodeFromChars(CredentialId),
            Base64Url.DecodeFromChars(PublicKey),
            CreatedAt,
            SignCount,
            [.. Transports],
            IsUserVerified,
            IsBackupEligible,
            IsBackedUp,
            Base64Url.DecodeFromChars(AttestationObject),
            Base64Url.DecodeFromChars(ClientDataJson));
    }
}