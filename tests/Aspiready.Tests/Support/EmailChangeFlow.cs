using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Features.Accounts.Grants;
using Aspiready.Core.Infrastructure.Messaging;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Support;

internal static class EmailChangeFlow
{
    public const string Path = "/api/account/email-change";

    public const string ResendPath = "/api/account/email-change/resend";

    public const string ConfirmationPath = "/api/account/email-change/confirmation";

    public static async Task PrepareAsync(IntegrationFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        await fixture.DiscardWorkerAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
        _ = await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.EmailChangeEmailQueue).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> RequestAsync(IntegrationFixture fixture, SeededAccount account, string? email, Guid? grantId = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);
        ArgumentNullException.ThrowIfNull(account);

        Guid grant = grantId ?? await GrantAsync(fixture, account.AccountId).ConfigureAwait(false);

        return await account.Session.PostAsync(Path, new { grantId = grant, email }).ConfigureAwait(false);
    }

    public static async Task<Guid> GrantAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        return await GrantFlow.SeedGrantedAsync(fixture, accountId, SensitiveOperations.EmailChange, accountId.ToString()).ConfigureAwait(false);
    }

    public static async Task<AccountEmailChange> SeedAsync(
        IntegrationFixture fixture,
        Guid accountId,
        string newEmail,
        EmailChangeState state = EmailChangeState.CodePending,
        bool addressInUse = false,
        string? code = null,
        TimeSpan? codeAge = null)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        Guid id = Guid.CreateVersion7(now);
        AccountEmailChange change = new()
        {
            Id = id,
            AccountId = accountId,
            NewEmail = newEmail,
            NormalizedNewEmail = newEmail.ToUpperInvariant(),
            AddressInUse = addressInUse,
            State = state,
            CodeHash = code is null ? null : EmailChangeCode.Hash(id, code),
            CodeRequestedAt = now - (codeAge ?? TimeSpan.Zero),
            CodeIssuedAt = code is null ? null : now - (codeAge ?? TimeSpan.Zero),
            PreviousEmail = state == EmailChangeState.Confirmed ? "previous@example.test" : null,
            Language = "en",
            CreatedAt = now - (codeAge ?? TimeSpan.Zero),
            ExpiresAt = now - (codeAge ?? TimeSpan.Zero) + AccountEmailChange.Lifetime,
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.AccountEmailChanges.Add(change);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return change;
    }

    public static async Task<IReadOnlyList<AccountEmailChange>> ChangesAsync(IntegrationFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.AccountEmailChanges.AsNoTracking().OrderBy(change => change.CreatedAt).ThenBy(change => change.Id).ToListAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task<Account> AccountAsync(IntegrationFixture fixture, Guid accountId)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.Users.AsNoTracking().SingleAsync(account => account.Id == accountId, TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    public static async Task AssertQueuedAsync(IntegrationFixture fixture, int expected)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        int queued = 0;

        if (expected > 0)
        {
            await Eventually.HoldsAsync(
                async () =>
                {
                    queued += await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.EmailChangeEmailQueue).ConfigureAwait(false);

                    return queued >= expected;
                },
                $"{expected} e-mail change messages are queued").ConfigureAwait(false);
        }

        await Task.Delay(TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken).ConfigureAwait(false);
        queued += await fixture.TakeRabbitMqMessagesAsync(MessagingHostingExtensions.EmailChangeEmailQueue).ConfigureAwait(false);

        Assert.Equal(expected, queued);
    }

    public static async Task<Guid> AddTombstoneAsync(IntegrationFixture fixture)
    {
        ArgumentNullException.ThrowIfNull(fixture);

        Account tombstone = new()
        {
            Id = Guid.CreateVersion7(),
            Language = "en",
            Status = AccountStatus.Deleted,
            CreatedAt = fixture.Time.GetStorableUtcNow(),
            DeletedAt = fixture.Time.GetStorableUtcNow(),
        };

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.Users.Add(tombstone);
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }

        return tombstone.Id;
    }
}