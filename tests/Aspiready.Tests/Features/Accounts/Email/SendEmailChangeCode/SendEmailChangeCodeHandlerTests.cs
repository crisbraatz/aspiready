using System.Globalization;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Features.Accounts.Email.SendEmailChangeCode;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Tests.Features.Accounts.Email.SendEmailChangeCode;

[Trait("Category", "Integration")]
public sealed class SendEmailChangeCodeHandlerTests : IAsyncLifetime
{
    private const string DeadLetterQueue = "wolverine-dead-letter-queue";

    private const string CurrentAddress = "current-person@example.test";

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
    public async Task ACodeGoesToTheNewAddressInTheAccountLanguageAndIsStoredOnlyAsAHash()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId, language: "pt-BR").ConfigureAwait(true);

        await InvokeAsync(new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt)).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);
        string code = CodeIn(content);
        AccountEmailChange stored = await ReadAsync(fixture, change.Id).ConfigureAwait(true);

        Assert.Equal($"Confirme seu novo e-mail do {ProductIdentity.Current.Display}", content.Subject);
        Assert.Equal(NewAddress, content.RecipientAddress);
        Assert.Equal(EmailChangeCode.Hash(change.Id, code), stored.CodeHash);
        Assert.Equal(fixture.Time.GetStorableUtcNow(), stored.CodeIssuedAt);
        Assert.Equal(1, await CountAuditAsync(fixture, AuditActions.EmailChangeCodeSent).ConfigureAwait(true));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(NewAddress, StringComparison.OrdinalIgnoreCase) || message.Contains(CurrentAddress, StringComparison.OrdinalIgnoreCase) || message.Contains(code, StringComparison.Ordinal) || message.Contains(stored.CodeHash!, StringComparison.Ordinal));
        Assert.Contains(fixture.Logs.Messages, message => message.Contains(change.Id.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheAuditEntryNamesTheAccountAndNothingElse()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId).ConfigureAwait(true);

        await InvokeAsync(new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt)).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry entry = await platform.AuditEntries.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(AuditActions.EmailChangeCodeSent, entry.Action);
            Assert.Equal(accountId, entry.SubjectId);
            Assert.Null(entry.ActorAccountId);
            Assert.Null(entry.ClientAddressHash);
            Assert.Null(entry.OrganizationId);
        }
    }

    [Fact]
    public async Task ATakenAddressGetsTheNoticeWithoutACodeAndNothingIsMinted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId, addressInUse: true).ConfigureAwait(true);

        await InvokeAsync(new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt)).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt)).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);
        AccountEmailChange stored = await ReadAsync(fixture, change.Id).ConfigureAwait(true);

        Assert.Equal($"About your request to use this e-mail address on {ProductIdentity.Current.Display}", content.Subject);
        Assert.Equal(NewAddress, content.RecipientAddress);
        Assert.DoesNotContain(content.TextBody.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries), word => word.Length == EmailChangeCode.Length && word.All(char.IsAsciiDigit));
        Assert.Null(stored.CodeHash);
        _ = Assert.NotNull(stored.CodeIssuedAt);
        Assert.Equal(0, await CountAuditAsync(fixture, action: null).ConfigureAwait(true));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(NewAddress, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AMessageThatIsNoLongerTheLatestRequestSendsNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId).ConfigureAwait(true);
        DateTimeOffset firstRequest = change.CodeRequestedAt;
        await SetCodeRequestedAtAsync(fixture, change.Id, firstRequest + TimeSpan.FromSeconds(60)).ConfigureAwait(true);

        await InvokeAsync(new SendEmailChangeCodeCommand(change.Id, firstRequest)).ConfigureAwait(true);

        await AssertNothingHappenedAsync(fixture, change.Id).ConfigureAwait(true);
    }

    [Fact]
    public async Task AResendMintsANewCodeThatReplacesThePreviousOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt)).ConfigureAwait(true);

        fixture.Time.Advance(TimeSpan.FromSeconds(61));
        DateTimeOffset resentAt = fixture.Time.GetStorableUtcNow();
        await SetCodeRequestedAtAsync(fixture, change.Id, resentAt, clearCode: true).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangeCodeCommand(change.Id, resentAt)).ConfigureAwait(true);

        AccountEmailChange stored = await ReadAsync(fixture, change.Id).ConfigureAwait(true);
        string secondCode = CodeIn(fixture.Emails.Delivered[1]);

        Assert.Equal(2, fixture.Emails.Delivered.Count);
        Assert.Equal(EmailChangeCode.Hash(change.Id, secondCode), stored.CodeHash);
        Assert.Equal(resentAt, stored.CodeIssuedAt);
        Assert.Equal(2, await CountAuditAsync(fixture, AuditActions.EmailChangeCodeSent).ConfigureAwait(true));
    }

    [Fact]
    public async Task ARedeliveredMessageForTheSameRequestSendsOnlyOneEmail()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId).ConfigureAwait(true);
        SendEmailChangeCodeCommand command = new(change.Id, change.CodeRequestedAt);

        await InvokeAsync(command).ConfigureAwait(true);
        string hash = (await ReadAsync(fixture, change.Id).ConfigureAwait(true)).CodeHash!;
        await InvokeAsync(command).ConfigureAwait(true);

        _ = Assert.Single(fixture.Emails.Delivered);
        Assert.Equal(hash, (await ReadAsync(fixture, change.Id).ConfigureAwait(true)).CodeHash);
        Assert.Equal(1, await CountAuditAsync(fixture, AuditActions.EmailChangeCodeSent).ConfigureAwait(true));
    }

    [Fact]
    public async Task ABlockedOrDeletedAccountSendsNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid blockedId = await SeedAccountAsync(fixture, AccountStatus.Blocked, "blocked-current@example.test").ConfigureAwait(true);
        Guid deletedId = await SeedAccountAsync(fixture, AccountStatus.Deleted, "deleted-current@example.test").ConfigureAwait(true);
        AccountEmailChange blocked = await SeedChangeAsync(fixture, blockedId).ConfigureAwait(true);
        AccountEmailChange deleted = await SeedChangeAsync(fixture, deletedId).ConfigureAwait(true);

        await InvokeAsync(new SendEmailChangeCodeCommand(blocked.Id, blocked.CodeRequestedAt)).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangeCodeCommand(deleted.Id, deleted.CodeRequestedAt)).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
        Assert.Null((await ReadAsync(fixture, blocked.Id).ConfigureAwait(true)).CodeHash);
        Assert.Null((await ReadAsync(fixture, deleted.Id).ConfigureAwait(true)).CodeHash);
        Assert.Equal(0, await CountAuditAsync(fixture, action: null).ConfigureAwait(true));
    }

    [Fact]
    public async Task AMissingExpiredConfirmedOrExhaustedChangeSendsNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange expired = await SeedChangeAsync(fixture, accountId).ConfigureAwait(true);
        fixture.Time.Advance(AccountEmailChange.Lifetime);
        Guid confirmedAccount = await SeedAccountAsync(fixture, AccountStatus.Active, "confirmed-current@example.test").ConfigureAwait(true);
        Guid exhaustedAccount = await SeedAccountAsync(fixture, AccountStatus.Active, "exhausted-current@example.test").ConfigureAwait(true);
        AccountEmailChange confirmed = await SeedChangeAsync(fixture, confirmedAccount, state: EmailChangeState.Confirmed).ConfigureAwait(true);
        AccountEmailChange exhausted = await SeedChangeAsync(fixture, exhaustedAccount, failedAttempts: AccountEmailChange.MaxFailedAttempts).ConfigureAwait(true);

        await InvokeAsync(new SendEmailChangeCodeCommand(Guid.CreateVersion7(), fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangeCodeCommand(expired.Id, expired.CodeRequestedAt)).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangeCodeCommand(confirmed.Id, confirmed.CodeRequestedAt)).ConfigureAwait(true);
        await InvokeAsync(new SendEmailChangeCodeCommand(exhausted.Id, exhausted.CodeRequestedAt)).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
        Assert.Equal(0, await CountAuditAsync(fixture, action: null).ConfigureAwait(true));
    }

    [Fact]
    public async Task SenderExceptionRollsBackTheHashAndTheAuditEntry()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new InvalidOperationException("The sender failed.");

        _ = await Assert.ThrowsAnyAsync<Exception>(() => InvokeAsync(new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt))).ConfigureAwait(true);

        await AssertNothingHappenedAsync(fixture, change.Id).ConfigureAwait(true);
    }

    [Fact]
    public async Task PublishingTheCommandDeliversItThroughTheDurableQueueAndTheListener()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId, language: "es").ConfigureAwait(true);

        await worker.MessageBus().PublishAsync(new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt)).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the code e-mail is delivered").ConfigureAwait(true);

        Assert.Equal($"Confirma tu nuevo correo electrónico de {ProductIdentity.Current.Display}", fixture.Emails.Delivered[0].Subject);
    }

    [Fact]
    public async Task PermanentFailureMovesTheMessageToTheDeadLetterQueueWithoutLoggingTheAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new PermanentEmailDeliveryException("SMTP delivery failed permanently with status 550.");

        await worker.MessageBus().PublishAsync(new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt)).ConfigureAwait(true);

        await Eventually.HoldsAsync(async () => await fixture.CountRabbitMqMessagesAsync(DeadLetterQueue).ConfigureAwait(false) == 1, "the message is dead-lettered").ConfigureAwait(true);

        Assert.Equal(1, fixture.Emails.Attempts);
        Assert.Empty(fixture.Emails.Delivered);
        Assert.Null((await ReadAsync(fixture, change.Id).ConfigureAwait(true)).CodeHash);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(NewAddress, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(LocalizationMode.SingleLanguage, "es", "pt-BR", "Confirma tu nuevo correo electrónico de {0}")]
    [InlineData(LocalizationMode.MultiLanguage, "es", "pt-BR", "Confirme seu novo e-mail do {0}")]
    public async Task SingleLanguageInstallationsUseTheConfiguredLanguageAndMultiUsesTheAccountLanguage(string mode, string configuredLanguage, string accountLanguage, string subjectTemplate)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture).ConfigureAwait(true);
        AccountEmailChange change = await SeedChangeAsync(fixture, accountId, language: accountLanguage).ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AccountEmailChange tracked = await platform.AccountEmailChanges.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            Account account = await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(fixture.Logs)));

            await SendEmailChangeCodeHandler.HandleAsync(
                new SendEmailChangeCodeCommand(change.Id, change.CodeRequestedAt),
                new EmailChangeDelivery(tracked, account),
                platform,
                fixture.Emails,
                fixture.Time,
                Options.Create(new LocalizationOptions { Mode = mode, Language = configuredLanguage }),
                loggerFactory.CreateLogger<SendEmailChangeCodeCommand>(),
                new Envelope(),
                TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        Assert.Equal(string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display), Assert.Single(fixture.Emails.Delivered).Subject);
    }

    private static async Task InvokeAsync(SendEmailChangeCodeCommand command)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await worker.MessageBus().InvokeAsync(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static string CodeIn(EmailContent content)
    {
        string[] words = content.TextBody.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

        return Assert.Single(words, word => word.Length == EmailChangeCode.Length && word.All(char.IsAsciiDigit));
    }

    private static async Task AssertNothingHappenedAsync(IntegrationFixture fixture, Guid changeId)
    {
        AccountEmailChange stored = await ReadAsync(fixture, changeId).ConfigureAwait(false);

        Assert.Empty(fixture.Emails.Delivered);
        Assert.Null(stored.CodeHash);
        Assert.Null(stored.CodeIssuedAt);
        Assert.Equal(0, await CountAuditAsync(fixture, action: null).ConfigureAwait(false));
    }

    private static async Task<int> CountAuditAsync(IntegrationFixture fixture, string? action)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AuditEntries.CountAsync(entry => action == null || entry.Action == action, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<AccountEmailChange> ReadAsync(IntegrationFixture fixture, Guid changeId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AccountEmailChanges.AsNoTracking().SingleAsync(change => change.Id == changeId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task SetCodeRequestedAtAsync(IntegrationFixture fixture, Guid changeId, DateTimeOffset requestedAt, bool clearCode = false)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            AccountEmailChange change = await platform.AccountEmailChanges.SingleAsync(candidate => candidate.Id == changeId, TestContext.Current.CancellationToken).ConfigureAwait(false);
            change.CodeRequestedAt = requestedAt;
            change.ExpiresAt = requestedAt + AccountEmailChange.Lifetime;

            if (clearCode)
            {
                change.CodeHash = null;
                change.CodeIssuedAt = null;
            }

            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Guid> SeedAccountAsync(IntegrationFixture fixture, AccountStatus status = AccountStatus.Active, string email = CurrentAddress)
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
            Language = "en",
            Status = status,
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

    private static async Task<AccountEmailChange> SeedChangeAsync(
        IntegrationFixture fixture,
        Guid accountId,
        string language = "en",
        bool addressInUse = false,
        EmailChangeState state = EmailChangeState.CodePending,
        int failedAttempts = 0)
    {
        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        AccountEmailChange change = new()
        {
            Id = Guid.CreateVersion7(now),
            AccountId = accountId,
            NewEmail = NewAddress,
            NormalizedNewEmail = NewAddress.ToUpperInvariant(),
            AddressInUse = addressInUse,
            State = state,
            CodeRequestedAt = now,
            FailedAttempts = failedAttempts,
            Language = language,
            CreatedAt = now,
            ExpiresAt = now + AccountEmailChange.Lifetime,
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.AccountEmailChanges.Add(change);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return change;
    }
}