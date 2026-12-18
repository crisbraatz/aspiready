using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.Extensions.Hosting;

using Wolverine;

namespace Aspiready.Tests.Features.Platform.Organizations.Notifications.SendOrganizationStatusNotificationEmail;

[Trait("Category", "Integration")]
public sealed class SendOrganizationStatusNotificationEmailHandlerTests : IAsyncLifetime
{
    private const string Recipient = "org-admin@example.test";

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
    public async Task AMissingAccountOrOrganizationIsSkippedWithoutSending()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new SendOrganizationStatusNotificationEmailCommand(Guid.CreateVersion7(), seeded.Organization.Id, OrganizationStatusNotificationKind.Suspended, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);
        await worker.MessageBus().InvokeAsync(new SendOrganizationStatusNotificationEmailCommand(accountId, Guid.CreateVersion7(), OrganizationStatusNotificationKind.Suspended, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task InvokingTheHandlerSendsOneEmailInTheAccountLanguageWithoutLoggingPersonalData()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme & Sons", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "pt-BR").ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new SendOrganizationStatusNotificationEmailCommand(accountId, seeded.Organization.Id, OrganizationStatusNotificationKind.Suspended, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);

        Assert.Equal(Recipient, content.RecipientAddress);
        Assert.Equal($"Sua organização no {ProductIdentity.Current.Display} foi suspensa", content.Subject);
        Assert.Contains("Acme &amp; Sons", content.HtmlBody, StringComparison.Ordinal);
        Assert.Contains("/pt-BR/", content.TextBody, StringComparison.Ordinal);
        Assert.Contains(fixture.Logs.Messages, message => message.Contains(accountId.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Recipient, StringComparison.OrdinalIgnoreCase) || message.Contains(RecipientName, StringComparison.Ordinal) || message.Contains("Acme", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PublishingTheCommandDeliversItThroughTheDurableQueueAndTheListener()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "es").ConfigureAwait(true);

        await worker.MessageBus().PublishAsync(new SendOrganizationStatusNotificationEmailCommand(accountId, seeded.Organization.Id, OrganizationStatusNotificationKind.Reactivated, OccurredAt)).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notification is delivered").ConfigureAwait(true);

        Assert.Equal($"Tu organización en {ProductIdentity.Current.Display} fue reactivada", fixture.Emails.Delivered[0].Subject);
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
}