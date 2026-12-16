using Aspiready.Core.Common.Email;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Notes.Notifications.SendNoteDeletedEmail;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.Extensions.Hosting;

using Wolverine;

namespace Aspiready.Tests.Features.Notes.Notifications.SendNoteDeletedEmail;

[Trait("Category", "Integration")]
public sealed class SendNoteDeletedEmailHandlerTests : IAsyncLifetime
{
    private const string Recipient = "author-person@example.test";

    private const string RecipientName = "Mara Author";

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
    public async Task AMissingDeletedOrAddresslessAccountAndAMissingOrganizationAreSkippedWithoutSending()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        Guid deleted = await SeedAccountAsync(fixture, "deleted@example.test", "en", AccountStatus.Deleted, hasAddress: true).ConfigureAwait(true);
        Guid addressless = await SeedAccountAsync(fixture, "addressless@example.test", "en", AccountStatus.Active, hasAddress: false).ConfigureAwait(true);
        Guid active = await SeedAccountAsync(fixture, Recipient, "en", AccountStatus.Active, hasAddress: true).ConfigureAwait(true);

        foreach ((Guid accountId, Guid organizationId) in new[] { (Guid.CreateVersion7(), seeded.Organization.Id), (deleted, seeded.Organization.Id), (addressless, seeded.Organization.Id), (active, Guid.CreateVersion7()) })
        {
            await worker.MessageBus().InvokeAsync(new SendNoteDeletedEmailCommand(accountId, organizationId, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        Assert.Empty(fixture.Emails.Delivered);
    }

    [Fact]
    public async Task InvokingTheHandlerSendsOneEmailInTheAccountLanguageWithoutLoggingPersonalData()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        SeededOrganization seeded = await OrganizationSeed.SeedAsync(fixture, "Acme & Sons", "owner@example.test", status: OrganizationStatus.Active).ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, Recipient, "pt-BR", AccountStatus.Active, hasAddress: true).ConfigureAwait(true);

        await worker.MessageBus().InvokeAsync(new SendNoteDeletedEmailCommand(accountId, seeded.Organization.Id, OccurredAt), TestContext.Current.CancellationToken).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);

        Assert.Equal(Recipient, content.RecipientAddress);
        Assert.Equal("Um administrador excluiu uma nota sua", content.Subject);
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
        Guid accountId = await SeedAccountAsync(fixture, Recipient, "es", AccountStatus.Active, hasAddress: true).ConfigureAwait(true);

        await worker.MessageBus().PublishAsync(new SendNoteDeletedEmailCommand(accountId, seeded.Organization.Id, OccurredAt)).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the notice is delivered").ConfigureAwait(true);

        Assert.Equal("Un administrador eliminó una nota tuya", fixture.Emails.Delivered[0].Subject);
    }

    private static async Task<Guid> SeedAccountAsync(IntegrationFixture fixture, string email, string language, AccountStatus status, bool hasAddress)
    {
        Account account = new()
        {
            Id = Guid.CreateVersion7(),
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = hasAddress ? email : null,
            NormalizedEmail = hasAddress ? email.ToUpperInvariant() : null,
            EmailConfirmed = hasAddress,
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