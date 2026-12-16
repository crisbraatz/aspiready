using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;
using Wolverine.Attributes;

namespace Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;

[NonTransactional]
public static partial class SendNoteDeletedEmailHandler
{
    private const string TemplateName = "NoteDeletedEmail";

    public static async Task<NoteDeletedEmailRecipient?> LoadAsync(
        SendNoteDeletedEmailCommand command,
        PlatformDbContext platform,
        IOptions<LocalizationOptions> localization,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(platform);
        ArgumentNullException.ThrowIfNull(localization);

        Account? account = await platform.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == command.AuthorAccountId, cancellationToken)
            .ConfigureAwait(false);

        string? organizationName = await platform.Organizations
            .Where(organization => organization.Id == command.OrganizationId)
            .Select(organization => organization.Name)
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        return account is null || account.Status == AccountStatus.Deleted || account.Email is null || organizationName is null
            ? null
            : new NoteDeletedEmailRecipient(account.Id, account.Email, account.Name, AccountEmailLanguage.Choose(localization.Value, account), organizationName);
    }

    public static HandlerContinuation Validate(NoteDeletedEmailRecipient? recipient)
    {
        return recipient is null ? HandlerContinuation.Stop : HandlerContinuation.Continue;
    }

    public static async Task HandleAsync(
        SendNoteDeletedEmailCommand command,
        NoteDeletedEmailRecipient recipient,
        NoteDeletedEmailComposer composer,
        IEmailSender sender,
        ILogger<SendNoteDeletedEmailCommand> logger,
        Envelope envelope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentNullException.ThrowIfNull(recipient);
        ArgumentNullException.ThrowIfNull(composer);
        ArgumentNullException.ThrowIfNull(sender);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(envelope);

        EmailContent content = composer.Compose(recipient.Address, recipient.Name, recipient.Language, recipient.OrganizationName, command.OccurredAt);

        LogSending(logger, recipient.AccountId, command.OrganizationId, TemplateName, recipient.Language, envelope.Attempts);

        await sender.SendAsync(content, cancellationToken).ConfigureAwait(false);

        LogSent(logger, recipient.AccountId, command.OrganizationId, TemplateName, recipient.Language);
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Sending note deleted notice to account {AccountId} for organization {OrganizationId} with template {Template} in {Language}, attempt {Attempt}.")]
    private static partial void LogSending(ILogger logger, Guid accountId, Guid organizationId, string template, string language, int attempt);

    [LoggerMessage(EventId = 2, Level = LogLevel.Information, Message = "Sent note deleted notice to account {AccountId} for organization {OrganizationId} with template {Template} in {Language}.")]
    private static partial void LogSent(ILogger logger, Guid accountId, Guid organizationId, string template, string language);
}