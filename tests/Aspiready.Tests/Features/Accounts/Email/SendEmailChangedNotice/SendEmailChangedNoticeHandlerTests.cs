using System.Globalization;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangedNotice;
using Aspiready.Core.Features.Platform.Support;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Tests.Features.Accounts.Email.SendEmailChangedNotice;

[Trait("Category", "Integration")]
public sealed class SendEmailChangedNoticeHandlerTests : IAsyncLifetime
{
    private const string DeadLetterQueue = "wolverine-dead-letter-queue";

    private const string OldAddress = "old-person@example.test";

    private const string NewAddress = "new-person@example.test";

    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        _ = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheNoticeGoesToTheOldAddressInTheAccountLanguageAndTheRowIsDeleted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "pt-BR").ConfigureAwait(true);
        AccountEmailChange change = await SeedConfirmedAsync(fixture, accountId).ConfigureAwait(true);

        await InvokeAsync(new SendEmailChangedNoticeCommand(change.Id, fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);

        Assert.Equal($"O e-mail da sua conta do {ProductIdentity.Current.Display} foi alterado", content.Subject);
        Assert.Equal(OldAddress, content.RecipientAddress);
        Assert.DoesNotContain(NewAddress, content.TextBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(NewAddress, content.HtmlBody, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(OldAddress, StringComparison.OrdinalIgnoreCase) || message.Contains(NewAddress, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(fixture.Logs.Messages, message => message.Contains(accountId.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARedeliveredMessageAfterTheRowIsGoneSendsNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountEmailChange change = await SeedConfirmedAsync(fixture, accountId).ConfigureAwait(true);
        SendEmailChangedNoticeCommand command = new(change.Id, fixture.Time.GetStorableUtcNow());

        await InvokeAsync(command).ConfigureAwait(true);
        await InvokeAsync(command).ConfigureAwait(true);

        _ = Assert.Single(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task APendingRowOrOneWithoutAPreviousAddressSendsNothingAndStaysUntouched()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid pendingAccount = await SeedAccountAsync(fixture, "en", "pending-account@example.test").ConfigureAwait(true);
        Guid bareAccount = await SeedAccountAsync(fixture, "en", "bare-account@example.test").ConfigureAwait(true);
        AccountEmailChange pending = await EmailChangeFlow.SeedAsync(fixture, pendingAccount, NewAddress, code: "042917").ConfigureAwait(true);
        AccountEmailChange bare = await EmailChangeFlow.SeedAsync(fixture, bareAccount, NewAddress, EmailChangeState.Confirmed).ConfigureAwait(true);
        await ClearPreviousAsync(fixture, bare.Id).ConfigureAwait(true);

        await InvokeAsync(new SendEmailChangedNoticeCommand(pending.Id, fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangedNoticeCommand(bare.Id, fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangedNoticeCommand(Guid.CreateVersion7(), fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
        Assert.Equal(2, (await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).Count);
    }

    [Fact]
    public async Task SenderExceptionKeepsTheRowSoTheNoticeCanBeRetried()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountEmailChange change = await SeedConfirmedAsync(fixture, accountId).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new InvalidOperationException("The sender failed.");

        _ = await Assert.ThrowsAnyAsync<Exception>(() => InvokeAsync(new SendEmailChangedNoticeCommand(change.Id, fixture.Time.GetStorableUtcNow()))).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
        _ = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
    }

    [Fact]
    public async Task PublishingTheCommandDeliversItThroughTheDurableQueueAndTheListener()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "es").ConfigureAwait(true);
        AccountEmailChange change = await SeedConfirmedAsync(fixture, accountId).ConfigureAwait(true);

        await worker.MessageBus().PublishAsync(new SendEmailChangedNoticeCommand(change.Id, fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notice is delivered").ConfigureAwait(true);

        Assert.Equal($"Se cambió el correo electrónico de tu cuenta de {ProductIdentity.Current.Display}", fixture.Emails.Delivered[0].Subject);
        Assert.Equal(OldAddress, fixture.Emails.Delivered[0].RecipientAddress);
    }

    [Fact]
    public async Task PermanentFailureMovesTheMessageToTheDeadLetterQueueWithoutLoggingTheAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountEmailChange change = await SeedConfirmedAsync(fixture, accountId).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new PermanentEmailDeliveryException("SMTP delivery failed permanently with status 550.");

        await worker.MessageBus().PublishAsync(new SendEmailChangedNoticeCommand(change.Id, fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);

        await Eventually.HoldsAsync(async () => await fixture.CountRabbitMqMessagesAsync(DeadLetterQueue).ConfigureAwait(false) == 1, "the message is dead-lettered").ConfigureAwait(true);

        Assert.Equal(1, fixture.Emails.Attempts);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(OldAddress, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(LocalizationMode.SingleLanguage, "es", "pt-BR", "Se cambió el correo electrónico de tu cuenta de {0}")]
    [InlineData(LocalizationMode.MultiLanguage, "es", "pt-BR", "O e-mail da sua conta do {0} foi alterado")]
    public async Task SingleLanguageInstallationsUseTheConfiguredLanguageAndMultiUsesTheAccountLanguage(string mode, string configuredLanguage, string accountLanguage, string subjectTemplate)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, accountLanguage).ConfigureAwait(true);
        AccountEmailChange change = await SeedConfirmedAsync(fixture, accountId).ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AccountEmailChange tracked = await platform.AccountEmailChanges.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            Account account = await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(fixture.Logs)));

            await SendEmailChangedNoticeHandler.HandleAsync(
                new SendEmailChangedNoticeCommand(change.Id, fixture.Time.GetStorableUtcNow()),
                new EmailChangeDelivery(tracked, account),
                platform,
                fixture.Emails,
                Options.Create(new LocalizationOptions { Mode = mode, Language = configuredLanguage }),
                Options.Create(new SupportOptions { Email = "help@example.test" }),
                loggerFactory.CreateLogger<SendEmailChangedNoticeCommand>(),
                new Envelope(),
                TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        EmailContent content = Assert.Single(fixture.Emails.Delivered);

        Assert.Equal(string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display), content.Subject);
        Assert.Contains("help@example.test", content.TextBody, StringComparison.Ordinal);
    }

    private static async Task InvokeAsync(SendEmailChangedNoticeCommand command)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await worker.MessageBus().InvokeAsync(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task ClearPreviousAsync(IntegrationFixture fixture, Guid changeId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.AccountEmailChanges
                .Where(change => change.Id == changeId)
                .ExecuteUpdateAsync(setters => setters.SetProperty(change => change.PreviousEmail, (string?)null), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static async Task<AccountEmailChange> SeedConfirmedAsync(IntegrationFixture fixture, Guid accountId)
    {
        AccountEmailChange change = await EmailChangeFlow.SeedAsync(fixture, accountId, NewAddress, EmailChangeState.Confirmed).ConfigureAwait(false);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = await platform.AccountEmailChanges
                .Where(candidate => candidate.Id == change.Id)
                .ExecuteUpdateAsync(setters => setters.SetProperty(candidate => candidate.PreviousEmail, OldAddress), TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }

        return change;
    }

    private static async Task<Guid> SeedAccountAsync(IntegrationFixture fixture, string language, string email = NewAddress)
    {
        Account account = new()
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            EmailConfirmed = true,
            Name = "Change Person",
            Language = language,
            Status = AccountStatus.Active,
            CreatedAt = fixture.Time.GetStorableUtcNow(),
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Users.Add(account);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return account.Id;
    }
}