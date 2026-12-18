using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.Extensions.Hosting;

using Wolverine;

namespace Aspiready.Tests.Features.Platform.Accounts.Notifications.SendAccountAdministrationNotificationEmail;

[Trait("Category", "Integration")]
public sealed class SendAccountAdministrationNotificationEmailHandlerTests : IAsyncLifetime
{
    private const string Recipient = "admin-person@example.test";

    private const string RecipientName = "Mara Person";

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
    public async Task AMissingAccountIsSkippedWithoutSending()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new SendAccountAdministrationNotificationEmailCommand(Guid.CreateVersion7(), AccountAdministrationNotificationKind.Blocked, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task InvokingTheHandlerSendsOneEmailInTheAccountLanguageWithoutLoggingPersonalData()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "pt-BR", AccountStatus.Active).ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new SendAccountAdministrationNotificationEmailCommand(accountId, AccountAdministrationNotificationKind.PlatformAdministratorGranted, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);

        Assert.Equal(Recipient, content.RecipientAddress);
        Assert.Equal($"Sua conta do {ProductIdentity.Current.Display} agora é administradora da plataforma", content.Subject);
        Assert.Contains("/pt-BR/", content.TextBody, StringComparison.Ordinal);
        Assert.Contains(fixture.Logs.Messages, message => message.Contains(accountId.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Recipient, StringComparison.OrdinalIgnoreCase) || message.Contains(RecipientName, StringComparison.Ordinal));
    }

    [Fact]
    public async Task ABlockedAccountStillReceivesTheNotificationThroughTheDurableQueue()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "es", AccountStatus.Blocked).ConfigureAwait(true);

        await worker.MessageBus().PublishAsync(new SendAccountAdministrationNotificationEmailCommand(accountId, AccountAdministrationNotificationKind.Blocked, OccurredAt)).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);

        Assert.Equal($"Tu cuenta de {ProductIdentity.Current.Display} fue bloqueada", fixture.Emails.Delivered[0].Subject);
    }

    private static async Task<Guid> SeedAccountAsync(IntegrationFixture fixture, string language, AccountStatus status)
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
            Status = status,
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
}