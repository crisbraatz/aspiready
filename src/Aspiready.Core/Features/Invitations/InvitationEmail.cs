using System.Net.Mail;

namespace Aspiready.Core.Features.Invitations;

public static class InvitationEmail
{
    public const string FormatCode = "invitation.email.format";

    public static bool IsValid(string? email)
    {
        return !string.IsNullOrWhiteSpace(email)
            && email.Length <= InvitationConfiguration.EmailMaxLength
            && email.AsSpan().IndexOfAny('\r', '\n') < 0
            && MailAddress.TryCreate(email, out MailAddress? address)
            && string.Equals(address.Address, email.Trim(), StringComparison.Ordinal);
    }
}