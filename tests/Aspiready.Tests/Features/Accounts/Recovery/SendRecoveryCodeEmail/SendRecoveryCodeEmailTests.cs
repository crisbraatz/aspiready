using System.Globalization;

using Aspiready.Core.Common.Branding;
using Aspiready.Core.Common.Email;
using Aspiready.Core.Common.Localization;
using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Recovery.SendRecoveryCodeEmail;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Features.Platform.Accounts;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Wolverine;

namespace Aspiready.Tests.Features.Accounts.Recovery.SendRecoveryCodeEmail;

[Trait("Category", "Integration")]
public sealed class SendRecoveryCodeEmailTests : IAsyncLifetime
{
    private const string DeadLetterQueue = "wolverine-dead-letter-queue";

    private const string Recipient = "recovery-person@example.test";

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
    public async Task AnActiveAccountGetsOneLocalizedEmailAndTheCodeIsStoredOnlyAsAHash()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "pt-BR").ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);

        EmailContent content = Assert.Single(fixture.Emails.Delivered);
        string code = CodeIn(content);
        AccountRecovery stored = await ReadAsync(fixture, recovery.Id).ConfigureAwait(true);

        Assert.Equal($"Seu código de recuperação do {ProductIdentity.Current.Display}", content.Subject);
        Assert.Equal(Recipient, content.RecipientAddress);
        Assert.Equal(RecoveryCode.Hash(recovery.Id, code), stored.CodeHash);
        Assert.Equal(fixture.Time.GetStorableUtcNow(), stored.CodeIssuedAt);
        Assert.Equal(1, await CountAuditAsync(fixture, AuditActions.RecoveryCodeSent).ConfigureAwait(true));
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Recipient, StringComparison.OrdinalIgnoreCase) || message.Contains(code, StringComparison.Ordinal) || message.Contains(stored.CodeHash!, StringComparison.Ordinal));
        Assert.Contains(fixture.Logs.Messages, message => message.Contains(recovery.Id.ToString(), StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheAuditEntryNamesTheAccountAndNothingElse()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry entry = await platform.AuditEntries.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(AuditActions.RecoveryCodeSent, entry.Action);
            Assert.Equal(accountId, entry.SubjectId);
            Assert.Null(entry.ActorAccountId);
            Assert.Null(entry.ClientAddressHash);
            Assert.Equal(fixture.Time.GetStorableUtcNow(), entry.OccurredAt);
        }
    }

    [Fact]
    public async Task AMessageThatIsNoLongerTheLatestRequestSendsNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);
        DateTimeOffset firstRequest = recovery.CodeRequestedAt;
        await SetCodeRequestedAtAsync(fixture, recovery.Id, firstRequest + TimeSpan.FromSeconds(60)).ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, firstRequest)).ConfigureAwait(true);

        await AssertNothingHappenedAsync(fixture, recovery.Id).ConfigureAwait(true);
    }

    [Fact]
    public async Task AResendMintsANewCodeThatReplacesThePreviousOne()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);
        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);
        string firstHash = (await ReadAsync(fixture, recovery.Id).ConfigureAwait(true)).CodeHash!;

        fixture.Time.Advance(TimeSpan.FromSeconds(61));
        DateTimeOffset resentAt = fixture.Time.GetStorableUtcNow();
        await SetCodeRequestedAtAsync(fixture, recovery.Id, resentAt).ConfigureAwait(true);
        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, resentAt)).ConfigureAwait(true);

        AccountRecovery stored = await ReadAsync(fixture, recovery.Id).ConfigureAwait(true);
        string secondCode = CodeIn(fixture.Emails.Delivered[1]);

        Assert.Equal(2, fixture.Emails.Delivered.Count);
        Assert.Equal(RecoveryCode.Hash(recovery.Id, secondCode), stored.CodeHash);
        Assert.Equal(resentAt, stored.CodeIssuedAt);
        Assert.Equal(2, await CountAuditAsync(fixture, AuditActions.RecoveryCodeSent).ConfigureAwait(true));
        Assert.True(firstHash.Length > 0);
    }

    [Fact]
    public async Task ARedeliveredMessageForTheSameRequestSendsOnlyOneEmail()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);
        SendRecoveryCodeEmailCommand command = new(recovery.Id, recovery.CodeRequestedAt);

        await InvokeAsync(command).ConfigureAwait(true);
        string hash = (await ReadAsync(fixture, recovery.Id).ConfigureAwait(true)).CodeHash!;
        await InvokeAsync(command).ConfigureAwait(true);

        _ = Assert.Single(fixture.Emails.Delivered);
        Assert.Equal(hash, (await ReadAsync(fixture, recovery.Id).ConfigureAwait(true)).CodeHash);
        Assert.Equal(1, await CountAuditAsync(fixture, AuditActions.RecoveryCodeSent).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnUnknownAddressSendsNothingAndMintsNoCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId: null).ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);

        await AssertNothingHappenedAsync(fixture, recovery.Id).ConfigureAwait(true);
    }

    [Fact]
    public async Task ABlockedAccountSendsNothingAndMintsNoCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en", AccountStatus.Blocked).ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);

        await AssertNothingHappenedAsync(fixture, recovery.Id).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAccountBlockedThroughThePlatformSendsNothingAndMintsNoCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount administrator = await PlatformAccountChangeSupport.SignInAdministratorAsync(fixture, api).ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        await PlatformAccountChangeSupport.BlockThroughThePlatformAsync(fixture, administrator, accountId).ConfigureAwait(true);
        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the block notification is delivered").ConfigureAwait(true);
        fixture.Emails.Clear();
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);

        AccountRecovery stored = await ReadAsync(fixture, recovery.Id).ConfigureAwait(true);
        Assert.Empty(fixture.Emails.Delivered);
        Assert.Null(stored.CodeHash);
        Assert.Null(stored.CodeIssuedAt);
    }

    [Fact]
    public async Task AnUnconfirmedAddressSendsNothingAndMintsNoCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en", emailConfirmed: false).ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);

        await AssertNothingHappenedAsync(fixture, recovery.Id).ConfigureAwait(true);
    }

    [Fact]
    public async Task AMissingRecoverySendsNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(Guid.CreateVersion7(), fixture.Time.GetStorableUtcNow())).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
        Assert.Equal(0, await CountAuditAsync(fixture, action: null).ConfigureAwait(true));
    }

    [Fact]
    public async Task AnExpiredOrSessionStageRecoverySendsNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountRecovery expired = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);
        AccountRecovery session = await SeedRecoveryAsync(fixture, accountId, RecoveryStage.SessionOpen).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(15));
        AccountRecovery openSession = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);
        await SetStageAsync(fixture, openSession.Id).ConfigureAwait(true);

        await InvokeAsync(new SendRecoveryCodeEmailCommand(expired.Id, expired.CodeRequestedAt)).ConfigureAwait(true);
        await InvokeAsync(new SendRecoveryCodeEmailCommand(session.Id, session.CodeRequestedAt)).ConfigureAwait(true);
        await InvokeAsync(new SendRecoveryCodeEmailCommand(openSession.Id, openSession.CodeRequestedAt)).ConfigureAwait(true);

        Assert.Empty(fixture.Emails.Delivered);
        Assert.Equal(0, await CountAuditAsync(fixture, action: null).ConfigureAwait(true));
    }

    [Fact]
    public async Task SenderExceptionRollsBackTheHashAndTheAuditEntry()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new InvalidOperationException("The sender failed.");

        _ = await Assert.ThrowsAnyAsync<Exception>(() => InvokeAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt))).ConfigureAwait(true);

        AccountRecovery stored = await ReadAsync(fixture, recovery.Id).ConfigureAwait(true);

        Assert.Null(stored.CodeHash);
        Assert.Null(stored.CodeIssuedAt);
        Assert.Equal(0, await CountAuditAsync(fixture, action: null).ConfigureAwait(true));
    }

    [Fact]
    public async Task PublishingTheCommandDeliversItThroughTheDurableQueueAndTheListener()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "es").ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);

        await worker.MessageBus().PublishAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);

        await Eventually.HoldsAsync(() => fixture.Emails.Delivered.Count == 1, "the code e-mail is delivered").ConfigureAwait(true);

        Assert.Equal($"Tu código de recuperación de {ProductIdentity.Current.Display}", fixture.Emails.Delivered[0].Subject);
    }

    [Fact]
    public async Task PermanentFailureMovesTheMessageToTheDeadLetterQueueWithoutLoggingTheAddress()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, "en").ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);
        fixture.Emails.FailureForAttempt = _ => new PermanentEmailDeliveryException("SMTP delivery failed permanently with status 550.");

        await worker.MessageBus().PublishAsync(new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt)).ConfigureAwait(true);

        await Eventually.HoldsAsync(async () => await fixture.CountRabbitMqMessagesAsync(DeadLetterQueue).ConfigureAwait(false) == 1, "the message is dead-lettered").ConfigureAwait(true);

        Assert.Equal(1, fixture.Emails.Attempts);
        Assert.Empty(fixture.Emails.Delivered);
        Assert.Null((await ReadAsync(fixture, recovery.Id).ConfigureAwait(true)).CodeHash);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(Recipient, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData(LocalizationMode.SingleLanguage, "es", "pt-BR", "Tu código de recuperación de {0}")]
    [InlineData(LocalizationMode.MultiLanguage, "es", "pt-BR", "Seu código de recuperação do {0}")]
    public async Task SingleLanguageInstallationsUseTheConfiguredLanguageAndMultiUsesTheAccountLanguage(string mode, string configuredLanguage, string accountLanguage, string subjectTemplate)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Guid accountId = await SeedAccountAsync(fixture, accountLanguage).ConfigureAwait(true);
        AccountRecovery recovery = await SeedRecoveryAsync(fixture, accountId).ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AccountRecovery tracked = await platform.AccountRecoveries.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            Account account = await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            using ILoggerFactory loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(fixture.Logs)));

            await SendRecoveryCodeEmailHandler.HandleAsync(
                new SendRecoveryCodeEmailCommand(recovery.Id, recovery.CodeRequestedAt),
                new RecoveryCodeDelivery(tracked, account),
                platform,
                fixture.Emails,
                fixture.Time,
                Options.Create(new LocalizationOptions { Mode = mode, Language = configuredLanguage }),
                loggerFactory.CreateLogger<SendRecoveryCodeEmailCommand>(),
                new Envelope(),
                TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        Assert.Equal(string.Format(CultureInfo.InvariantCulture, subjectTemplate, ProductIdentity.Current.Display), Assert.Single(fixture.Emails.Delivered).Subject);
    }

    private static async Task InvokeAsync(SendRecoveryCodeEmailCommand command)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        IHost worker = await fixture.GetWorkerAsync().ConfigureAwait(false);

        await worker.MessageBus().InvokeAsync(command, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static string CodeIn(EmailContent content)
    {
        string[] words = content.TextBody.Split([' ', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries);

        return Assert.Single(words, word => word.Length == RecoveryCode.Length && word.All(char.IsAsciiDigit));
    }

    private static async Task AssertNothingHappenedAsync(IntegrationFixture fixture, Guid recoveryId)
    {
        AccountRecovery stored = await ReadAsync(fixture, recoveryId).ConfigureAwait(false);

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

    private static async Task<AccountRecovery> ReadAsync(IntegrationFixture fixture, Guid recoveryId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AccountRecoveries.AsNoTracking().SingleAsync(recovery => recovery.Id == recoveryId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task SetCodeRequestedAtAsync(IntegrationFixture fixture, Guid recoveryId, DateTimeOffset requestedAt)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            AccountRecovery recovery = await platform.AccountRecoveries.SingleAsync(candidate => candidate.Id == recoveryId, TestContext.Current.CancellationToken).ConfigureAwait(false);
            recovery.CodeRequestedAt = requestedAt;
            recovery.ExpiresAt = requestedAt + AccountRecovery.Lifetime;
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task SetStageAsync(IntegrationFixture fixture, Guid recoveryId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            AccountRecovery recovery = await platform.AccountRecoveries.SingleAsync(candidate => candidate.Id == recoveryId, TestContext.Current.CancellationToken).ConfigureAwait(false);
            recovery.Stage = RecoveryStage.SessionOpen;
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<Guid> SeedAccountAsync(IntegrationFixture fixture, string language, AccountStatus status = AccountStatus.Active, bool emailConfirmed = true)
    {
        Account account = new()
        {
            Id = Guid.CreateVersion7(),
            UserName = Recipient,
            NormalizedUserName = Recipient.ToUpperInvariant(),
            Email = Recipient,
            NormalizedEmail = Recipient.ToUpperInvariant(),
            EmailConfirmed = emailConfirmed,
            Name = "Recovery Person",
            Language = language,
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

    private static async Task<AccountRecovery> SeedRecoveryAsync(IntegrationFixture fixture, Guid? accountId, RecoveryStage stage = RecoveryStage.ProofPending)
    {
        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        AccountRecovery recovery = new()
        {
            Id = Guid.CreateVersion7(now),
            AccountId = accountId,
            EmailHash = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)),
            Stage = stage,
            StateVersion = Guid.NewGuid(),
            CodeRequestedAt = now,
            CreatedAt = now,
            ExpiresAt = now + AccountRecovery.Lifetime,
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.AccountRecoveries.Add(recovery);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return recovery;
    }
}