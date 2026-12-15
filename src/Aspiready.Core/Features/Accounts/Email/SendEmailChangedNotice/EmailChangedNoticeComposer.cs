using System.Resources;

using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Platform.Support;

namespace Aspiready.Core.Features.Accounts.Email.SendEmailChangedNotice;

public static class EmailChangedNoticeComposer
{
    private static readonly ResourceManager Resources = new(
        $"{typeof(EmailChangedNoticeComposer).Namespace}.EmailChangedNotice",
        typeof(EmailChangedNoticeComposer).Assembly);

    public static EmailContent Compose(string recipientAddress, string language, DateTimeOffset occurredAt, SupportOptions support)
    {
        return SecurityNoticeComposer.Compose(Resources, recipientAddress, language, occurredAt, support);
    }
}