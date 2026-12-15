using System.Resources;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Platform.Support;

namespace Aspiready.Core.Features.Accounts.Deletion.SendAccountDeletedEmail;

public static class AccountDeletedEmailComposer
{
    private static readonly ResourceManager Resources = new(
        $"{typeof(AccountDeletedEmailComposer).Namespace}.AccountDeletedEmail",
        typeof(AccountDeletedEmailComposer).Assembly);

    public static EmailContent Compose(string recipientAddress, string language, DateTimeOffset occurredAt, SupportOptions support)
    {
        return SecurityNoticeComposer.Compose(Resources, recipientAddress, language, occurredAt, support);
    }
}