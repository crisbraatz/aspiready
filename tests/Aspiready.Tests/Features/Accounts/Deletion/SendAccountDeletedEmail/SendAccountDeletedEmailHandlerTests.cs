using System.Globalization;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts.Deletion.SendAccountDeletedEmail;
using Aspiready.Core.Features.Platform.Support;
using Aspiready.Tests.Infrastructure;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Tests.Features.Accounts.Deletion.SendAccountDeletedEmail;

[Trait("Category", "Integration")]
public sealed class SendAccountDeletedEmailHandlerTests : IAsyncLifetime
{
    private const string DeadLetterQueue = "wolverine-dead-letter-queue";

    private const string Address = "gone-person@example.test";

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
    public async Task TheConfirmationGoesToTheCapturedAddressInTheCapturedLanguageAndLogsNoAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = Guid.CreateVersion7();

        await InvokeAsync(new SendAccountDeletedEmailCommand(accountId, Address, "pt-BR", fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);

        Assert.Equal($"Sua conta do {ProductIdentity.Current.Display} foi excluída", content.Subject);
        Assert.Equal(Address, content.RecipientAddress);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Address, StringComparison.OrdinalIgnoreCase));
        Assert.Contains(fixture.Logs.Messages, message => message.Contains(accountId.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublishingTheCommandDeliversItThroughTheDurableQueueAndTheListener()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        await worker.MessageBus().PublishAsync(new SendAccountDeletedEmailCommand(Guid.CreateVersion7(), Address, "es", fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the confirmation is delivered").ConfigureAwait(true);

        Assert.Equal($"Tu cuenta de {ProductIdentity.Current.Display} fue eliminada", fixture.Emails.Delivered[0].Subject);
    }

    [Fact]
    public async Task PermanentFailureMovesTheMessageToTheDeadLetterQueueWithoutLoggingTheAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new PermanentEmailDeliveryException("SMTP delivery failed permanently with status 550.");

        await worker.MessageBus().PublishAsync(new SendAccountDeletedEmailCommand(Guid.CreateVersion7(), Address, "en", fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);

        await Eventually.HoldsAsync(async () => await fixture.CountRabbitMqMessagesAsync(DeadLetterQueue).ConfigureAwait(false) == 1, "the message is dead-lettered").ConfigureAwait(true);

        Assert.Equal(1, fixture.Emails.Attempts);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Address, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(LocalizationMode.SingleLanguage, "es", "pt-BR", "Tu cuenta de {0} fue eliminada")]
    [InlineData(LocalizationMode.MultiLanguage, "es", "pt-BR", "Sua conta do {0} foi excluída")]
    public async Task SingleLanguageInstallationsUseTheConfiguredLanguageAndMultiUsesTheCapturedOne(string mode, string configuredLanguage, string capturedLanguage, string subjectTemplate)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(fixture.Logs)));

        await SendAccountDeletedEmailHandler.HandleAsync(
            new SendAccountDeletedEmailCommand(Guid.CreateVersion7(), Address, capturedLanguage, fixture.Time.GetStorableUtcNow()),
            fixture.Emails,
            Options.Create(new LocalizationOptions { Mode = mode, Language = configuredLanguage }),
            Options.Create(new SupportOptions { Email = "help@example.test" }),
            loggerFactory.CreateLogger<SendAccountDeletedEmailCommand>(),
            new Envelope(),
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);

        Assert.Equal(string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display), content.Subject);
        Assert.Contains("help@example.test", content.TextBody, StringComparison.Ordinal);
    }

    private static async Task InvokeAsync(SendAccountDeletedEmailCommand command)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await worker.MessageBus().InvokeAsync(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }
}