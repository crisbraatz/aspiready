namespace Aspiready.Core.Common.Email;

public sealed record EmailContent(string RecipientAddress, string Subject, string TextBody, string HtmlBody);