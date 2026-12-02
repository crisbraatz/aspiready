using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Site;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Notifications.SendSecurityNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Tests.Features.Accounts.Notifications.SendSecurityNotificationEmail;

[Trait("Category", "Integration")]
public sealed class SendSecurityNotificationEmailHandlerTests : IAsyncLifetime
{
    private const string Recipient = "security-person@example.test";

    private const string RecipientName = "Securita Person";

    private static readonly DateTimeOffset OccurredAt = new(2026, 12, 2, 14, 5, 0, TimeSpan.Zero);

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
    public async Task MissingAccountIsSkippedWithoutSending()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new SendSecurityNotificationEmailCommand(Guid.CreateVersion7(), SecurityNotificationKind.TotpEnabled, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task InvokingTheHandlerSendsOneEmailInTheAccountLanguageWithoutLoggingPersonalData()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "pt-BR").ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new SendSecurityNotificationEmailCommand(accountId, SecurityNotificationKind.TotpDisabled, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);

        AssertDelivered(fixture, "A verificação em duas etapas foi desativada", "/pt-BR/account/security");
        Assert.Contains(fixture.Logs.Messages, message => message.Contains(accountId.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Recipient, StringComparison.OrdinalIgnoreCase) || message.Contains(RecipientName, StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublishingTheCommandDeliversItThroughTheDurableQueueAndTheListener()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "es").ConfigureAwait(true);

        await worker.MessageBus().PublishAsync(new SendSecurityNotificationEmailCommand(accountId, SecurityNotificationKind.TotpEnabled, OccurredAt)).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);

        AssertDelivered(fixture, "La verificación en dos pasos se activó", "/es/account/security");
    }

    [Theory]
    [InlineData(LocalizationMode.SingleLanguage, "es", "pt-BR", "La verificación en dos pasos se activó")]
    [InlineData(LocalizationMode.MultiLanguage, "es", "pt-BR", "A verificação em duas etapas foi ativada")]
    public async Task SingleLanguageInstallationsUseTheConfiguredLanguageAndMultiUsesTheAccountLanguage(string mode, string configuredLanguage, string accountLanguage, string subject)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, accountLanguage).ConfigureAwait(true);
        Account account = await ReadAccountAsync(fixture, accountId).ConfigureAwait(true);
        SecurityNotificationEmailComposer composer = new(Options.Create(new SiteOptions()));
        using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(fixture.Logs)));
        ILogger<SendSecurityNotificationEmailCommand> logger = loggerFactory.CreateLogger<SendSecurityNotificationEmailCommand>();

        await SendSecurityNotificationEmailHandler.HandleAsync(
            new SendSecurityNotificationEmailCommand(accountId, SecurityNotificationKind.TotpEnabled, OccurredAt),
            account,
            composer,
            fixture.Emails,
            Options.Create(new LocalizationOptions { Mode = mode, Language = configuredLanguage }),
            logger,
            new Envelope(),
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(subject, Assert.Single(fixture.Emails.Delivered).Subject);
    }

    private static async Task<Guid> SeedAccountAsync(IntegrationFixture fixture, string language)
    {
        Account account = new()
        {
            Id = Guid.CreateVersion7(),
            UserName = Recipient,
            NormalizedUserName = Recipient.ToUpperInvariant(),
            Email = Recipient,
            NormalizedEmail = Recipient.ToUpperInvariant(),
            EmailConfirmed = true,
            Name = RecipientName,
            Language = language,
            Status = AccountStatus.Active,
            CreatedAt = fixture.Time.GetUtcNow(),
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Users.Add(account);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return account.Id;
    }

    private static async Task<Account> ReadAccountAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.FindAsync([accountId], TestContext.Current.CancellationToken).ConfigureAwait(false) ?? throw new InvalidOperationException("The seeded account is missing.");
        }
    }

    private static void AssertDelivered(IntegrationFixture fixture, string subject, string linkPath)
    {
        EmailContent content = Assert.Single(fixture.Emails.Delivered);

        Assert.Equal(subject, content.Subject);
        Assert.Equal(Recipient, content.RecipientAddress);
        Assert.Contains(linkPath, content.TextBody, StringComparison.Ordinal);
    }
}