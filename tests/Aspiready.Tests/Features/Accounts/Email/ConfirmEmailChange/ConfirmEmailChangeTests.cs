using System.Net;
using System.Text.Json;

using Aspiready.Core.Common.Time;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Email;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Accounts.Email.ConfirmEmailChange;

[Trait("Category", "Integration")]
public sealed class ConfirmEmailChangeTests : IAsyncLifetime
{
    private const string Code = "042917";

    private const string NewAddress = "Brand.New@Example.test";

    public async ValueTask InitializeAsync()
    {
        await EmailChangeFlow.PrepareAsync(await IntegrationFixture.GetSharedAsync().ConfigureAwait(false)).ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ACorrectCodeChangesTheAddressAndTheSignInNameAndKeepsEveryCredentialAndSession()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        string totpKey = await TotpSeed.EnableAsync(api.Services, account.AccountId).ConfigureAwait(true);
        using SeededAccount session = await SignedInAsync(fixture, api, account.AccountId).ConfigureAwait(true);
        StartedSessionSnapshot before = await SnapshotAsync(fixture, account.AccountId).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

        using HttpResponseMessage response = await ConfirmAsync(session, Code).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Account stored = await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true);
        StartedSessionSnapshot after = await SnapshotAsync(fixture, account.AccountId).ConfigureAwait(true);

        Assert.Equal(NewAddress, stored.Email);
        Assert.Equal("BRAND.NEW@EXAMPLE.TEST", stored.NormalizedEmail);
        Assert.Equal(NewAddress, stored.UserName);
        Assert.Equal("BRAND.NEW@EXAMPLE.TEST", stored.NormalizedUserName);
        Assert.True(stored.EmailConfirmed);
        Assert.Equal(before, after);
        Assert.True(await TotpFlow.EnabledAsync(fixture, account.AccountId).ConfigureAwait(true));
        Assert.Equal(totpKey, await TotpFlow.KeyAsync(api.Services, account.AccountId).ConfigureAwait(true));

        AccountEmailChange row = Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));

        Assert.Equal(EmailChangeState.Confirmed, row.State);
        Assert.Equal(SeedEmail, row.PreviousEmail);
        Assert.Null(row.CodeHash);
        Assert.Equal(fixture.Time.GetStorableUtcNow() + AccountEmailChange.NoticeRetention, row.ExpiresAt);
        await EmailChangeFlow.AssertQueuedAsync(fixture, 1).ConfigureAwait(true);

        using HttpResponseMessage profile = await session.Session.GetAsync("/api/account/profile").ConfigureAwait(true);
        using JsonDocument profileBody = JsonDocument.Parse(await profile.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, profile.StatusCode);
        Assert.Equal(NewAddress, profileBody.RootElement.GetProperty("email").GetString());
    }

    [Fact]
    public async Task TheAuditEntryHoldsIdsOnlyAndNothingLogsAnAddressOrTheCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "audit-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

        using HttpResponseMessage response = await ConfirmAsync(account, Code).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            AuditEntry entry = await platform.AuditEntries.AsNoTracking().SingleAsync(candidate => candidate.Action == AuditActions.AccountEmailChanged, TestContext.Current.CancellationToken).ConfigureAwait(true);
            string dump = JsonSerializer.Serialize(entry);

            Assert.Equal(account.AccountId, entry.ActorAccountId);
            Assert.Equal(account.AccountId, entry.SubjectId);
            Assert.DoesNotContain("example.test", dump, StringComparison.OrdinalIgnoreCase);
        }

        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains("example.test", StringComparison.OrdinalIgnoreCase) || message.Contains(Code, StringComparison.Ordinal));
    }

    [Fact]
    public async Task OngoingRecoveriesOfTheAccountEndAndThoseOfOthersStay()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "recoveries-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount other = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "recoveries-other@example.test", platformAdministrator: false).ConfigureAwait(true);
        await SeedRecoveryAsync(fixture, account.AccountId).ConfigureAwait(true);
        await SeedRecoveryAsync(fixture, account.AccountId).ConfigureAwait(true);
        await SeedRecoveryAsync(fixture, other.AccountId).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

        using HttpResponseMessage response = await ConfirmAsync(account, Code).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(other.AccountId, Assert.Single(await RecoveryFlow.RecoveriesAsync(fixture).ConfigureAwait(true)).AccountId);
    }

    [Fact]
    public async Task APendingInvitationToTheOldAddressStaysBoundToIt()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        SeededOrganization organization = await OrganizationSeed.SeedAsync(fixture, "Acme", "responsible@example.test", provisioned: true, status: OrganizationStatus.Active).ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "invited-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        SeededInvitation invitation = await MemberInvitationSeed.AddAsync(fixture, organization.Organization.Id, "invited-before@example.test").ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

        using HttpResponseMessage response = await ConfirmAsync(account, Code).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Invitation[] invitations = await MemberInvitationSeed.ForOrganizationAsync(fixture, organization.Organization.Id).ConfigureAwait(true);
        Invitation stored = Assert.Single(invitations);
        Assert.Equal(invitation.Invitation.Id, stored.Id);
        Assert.Equal("invited-before@example.test", stored.Email);
        Assert.Equal(InvitationState.Pending, stored.State);
    }

    [Fact]
    public async Task PasskeySignInKeepsWorkingAfterTheChange()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SignInAccount account = await SignInAccount.CreateAsync(fixture, api).ConfigureAwait(true);
        using SeededAccount session = await SignedInAsync(fixture, api, account.AccountId).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);
        using HttpResponseMessage confirmed = await ConfirmAsync(session, Code).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.NoContent, confirmed.StatusCode);

        using ApiSession signIn = new(api);
        using HttpResponseMessage response = await SignInFlow.SignInWithAsync(signIn, account).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task FiveWrongCodesDeleteTheRequestAndTheCorrectOneIsThenRefused()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "attempts-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

        for (int attempt = 1; attempt <= AccountEmailChange.MaxFailedAttempts; attempt++)
        {
            using HttpResponseMessage wrong = await ConfirmAsync(account, "111111").ConfigureAwait(true);

            using JsonDocument problem = await ProblemAssert.HoldsAsync(wrong, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
            IReadOnlyList<AccountEmailChange> rows = await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true);

            if (attempt < AccountEmailChange.MaxFailedAttempts)
            {
                Assert.Equal(attempt, Assert.Single(rows).FailedAttempts);
            }
            else
            {
                Assert.Empty(rows);
            }
        }

        using HttpResponseMessage correct = await ConfirmAsync(account, Code).ConfigureAwait(true);

        using JsonDocument correctProblem = await ProblemAssert.HoldsAsync(correct, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        Assert.Equal("attempts-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
    }

    [Fact]
    public async Task AnExpiredRequestAnswersCodeInvalidAndChangesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "expired-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);
        fixture.Time.Advance(AccountEmailChange.Lifetime);

        using HttpResponseMessage response = await ConfirmAsync(account, Code).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        Assert.Equal("expired-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
        Assert.Equal(0, Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).FailedAttempts);
    }

    [Fact]
    public async Task ACodeWorksOnlyOnce()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "reuse-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);
        using HttpResponseMessage first = await ConfirmAsync(account, Code).ConfigureAwait(true);

        using HttpResponseMessage second = await ConfirmAsync(account, Code).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        using JsonDocument problem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        await EmailChangeFlow.AssertQueuedAsync(fixture, 1).ConfigureAwait(true);
    }

    [Fact]
    public async Task ACodeThatWasReplacedByAResendNoLongerWorks()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "replaced-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code, codeAge: TimeSpan.FromSeconds(61)).ConfigureAwait(true);
        using HttpResponseMessage resend = await account.Session.PostAsync(EmailChangeFlow.ResendPath, body: null).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.Accepted, resend.StatusCode);

        using HttpResponseMessage response = await ConfirmAsync(account, Code).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        Assert.Equal("replaced-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
    }

    [Fact]
    public async Task ARequestForAnAddressThatAlreadyHasAnAccountNeverConfirmsEvenWithAMatchingCode()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "taken-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, addressInUse: true, code: Code).ConfigureAwait(true);

        using HttpResponseMessage response = await ConfirmAsync(account, Code).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        Assert.Equal("taken-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
        Assert.Equal(1, Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).FailedAttempts);
    }

    [Fact]
    public async Task AnAddressTakenSinceTheRequestAnswers409AndDeletesTheRequest()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "late-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);
        _ = await PlatformScope.CreateAccountAsync(api.Services, NewAddress.ToUpperInvariant()).ConfigureAwait(true);

        using HttpResponseMessage response = await ConfirmAsync(account, Code).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Conflict, "emailChange.unavailable").ConfigureAwait(true);
        Assert.Equal("late-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
        Assert.Empty(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true));
        await EmailChangeFlow.AssertQueuedAsync(fixture, 0).ConfigureAwait(true);
    }

    [Fact]
    public async Task WithoutAPendingRequestOrWithOnlyAConfirmedOneTheAnswerIsCodeInvalid()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount none = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "none-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        using SeededAccount confirmed = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "confirmed-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, confirmed.AccountId, NewAddress, EmailChangeState.Confirmed, code: Code).ConfigureAwait(true);

        using HttpResponseMessage first = await ConfirmAsync(none, Code).ConfigureAwait(true);
        using HttpResponseMessage second = await ConfirmAsync(confirmed, Code).ConfigureAwait(true);

        using JsonDocument firstProblem = await ProblemAssert.HoldsAsync(first, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        using JsonDocument secondProblem = await ProblemAssert.HoldsAsync(second, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        Assert.Equal("confirmed-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, confirmed.AccountId).ConfigureAwait(true)).Email);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("1234567")]
    [InlineData("12345a")]
    public async Task AMalformedCodeAnswers400OnTheCodeFieldWithoutSpendingAnAttempt(string? code)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "format-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

        using HttpResponseMessage response = await ConfirmAsync(account, code).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "emailChange.codeInvalid").ConfigureAwait(true);
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty("code", out _));
        Assert.Equal(0, Assert.Single(await EmailChangeFlow.ChangesAsync(fixture).ConfigureAwait(true)).FailedAttempts);
    }

    [Fact]
    public async Task ACodeWithSpacesIsAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "spaces-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

        using HttpResponseMessage response = await ConfirmAsync(account, " 042 917 ").ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task VerificationsShareAPerAccountLimit()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["RateLimiting:EmailChangeVerification:PermitLimit"] = "2",
            ["RateLimiting:EmailChangeVerification:Window"] = "00:00:30",
        });
        await using (api.ConfigureAwait(true))
        {
            using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "limited-before@example.test", platformAdministrator: false).ConfigureAwait(true);
            _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

            using HttpResponseMessage first = await ConfirmAsync(account, "111111").ConfigureAwait(true);
            using HttpResponseMessage second = await ConfirmAsync(account, "111111").ConfigureAwait(true);
            using HttpResponseMessage limited = await ConfirmAsync(account, Code).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.BadRequest, first.StatusCode);
            Assert.Equal(HttpStatusCode.BadRequest, second.StatusCode);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(limited, HttpStatusCode.TooManyRequests, "rateLimit.exceeded").ConfigureAwait(true);
            Assert.True(limited.Headers.Contains("Retry-After"));
            Assert.Equal("limited-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
        }
    }

    [Fact]
    public async Task AnAnonymousRequestGets401AndAMissingAntiforgeryTokenGets400()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession anonymous = new(api);
        using SeededAccount account = await PlatformAdministratorSeed.SignedInAsync(fixture, api, "csrf-before@example.test", platformAdministrator: false).ConfigureAwait(true);
        _ = await EmailChangeFlow.SeedAsync(fixture, account.AccountId, NewAddress, code: Code).ConfigureAwait(true);

        using HttpResponseMessage unauthenticated = await anonymous.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = Code }).ConfigureAwait(true);
        using HttpResponseMessage withoutToken = await account.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code = Code }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument unauthenticatedProblem = await ProblemAssert.HoldsAsync(unauthenticated, HttpStatusCode.Unauthorized, "authentication.required").ConfigureAwait(true);
        using JsonDocument withoutTokenProblem = await ProblemAssert.HoldsAsync(withoutToken, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        Assert.Equal("csrf-before@example.test", (await EmailChangeFlow.AccountAsync(fixture, account.AccountId).ConfigureAwait(true)).Email);
    }

    private static string SeedEmail => InvitationSeed.DefaultEmail;

    private static async Task<HttpResponseMessage> ConfirmAsync(SeededAccount account, string? code)
    {
        return await account.Session.PostAsync(EmailChangeFlow.ConfirmationPath, new { code }).ConfigureAwait(false);
    }

    private static async Task<SeededAccount> SignedInAsync(IntegrationFixture fixture, ApiFactory api, Guid accountId)
    {
        StartedDeviceSession started = await SessionSeed.StartAsync(fixture, accountId).ConfigureAwait(false);
        SeededAccount seeded = new(api, accountId, started.Token);
        await seeded.Session.RefreshAntiforgeryAsync().ConfigureAwait(false);

        return seeded;
    }

    private static async Task SeedRecoveryAsync(IntegrationFixture fixture, Guid accountId)
    {
        DateTimeOffset now = fixture.Time.GetStorableUtcNow();
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            _ = platform.AccountRecoveries.Add(new AccountRecovery
            {
                Id = Guid.CreateVersion7(now),
                AccountId = accountId,
                EmailHash = "recovery-hash",
                Stage = RecoveryStage.ProofPending,
                StateVersion = Guid.NewGuid(),
                CodeRequestedAt = now,
                CreatedAt = now,
                ExpiresAt = now + AccountRecovery.Lifetime,
            });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<StartedSessionSnapshot> SnapshotAsync(IntegrationFixture fixture, Guid accountId)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            CancellationToken cancellationToken = TestContext.Current.CancellationToken;
            Account account = await platform.Users.AsNoTracking().SingleAsync(candidate => candidate.Id == accountId, cancellationToken).ConfigureAwait(false);

            List<byte[]> passkeys = await platform.UserPasskeys.Where(passkey => passkey.UserId == accountId).Select(passkey => passkey.CredentialId).ToListAsync(cancellationToken).ConfigureAwait(false);
            List<Guid> sessions = await platform.DeviceSessions.Where(candidate => candidate.AccountId == accountId).Select(candidate => candidate.Id).ToListAsync(cancellationToken).ConfigureAwait(false);
            List<Membership> memberships = await platform.Memberships.AsNoTracking().Where(membership => membership.AccountId == accountId).ToListAsync(cancellationToken).ConfigureAwait(false);

            return new StartedSessionSnapshot(
                account.SecurityStamp,
                account.RecoveryKeyHash,
                account.TwoFactorEnabled,
                account.Status,
                account.Name,
                string.Join(',', passkeys.Select(Convert.ToBase64String).Order(StringComparer.Ordinal)),
                string.Join(',', sessions.Order()),
                string.Join(',', memberships.Select(membership => $"{membership.OrganizationId}:{membership.Role}:{membership.Status}").Order(StringComparer.Ordinal)));
        }
    }

    private sealed record StartedSessionSnapshot(string? SecurityStamp, string? RecoveryKeyHash, bool TwoFactorEnabled, AccountStatus Status, string Name, string Passkeys, string Sessions, string Memberships);
}