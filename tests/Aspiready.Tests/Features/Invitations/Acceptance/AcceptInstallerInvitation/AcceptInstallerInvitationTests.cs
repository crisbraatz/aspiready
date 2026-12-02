using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Features.Accounts.Sessions;
using Aspiready.Core.Features.Audit;
using Aspiready.Core.Features.Invitations;
using Aspiready.Core.Features.Organizations;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Aspiready.Tests.Features.Invitations.Acceptance.AcceptInstallerInvitation;

[Trait("Category", "Integration")]
public sealed partial class AcceptInstallerInvitationTests : IAsyncLifetime
{
    private const string Name = "Ana Installer";

    private const string AcceptancePath = "/api/invitations/current/acceptance";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task HappyPathCreatesTheAccountThePasskeyTheGrantsAndTheSession()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture, language: "es").ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.77");
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, "  " + Name + "  ").ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, "  " + Name + "  ", authenticator.Create(options), language: "pt-BR").ConfigureAwait(true);
        string raw = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(raw);
        string recoveryKey = body.RootElement.GetProperty("recoveryKey").GetString()!;

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Matches(RecoveryKeyShape(), recoveryKey);
        await AssertAccountCreatedAsync(fixture, seeded, recoveryKey, authenticator.CredentialId).ConfigureAwait(true);
        AssertSessionIssued(session, seeded.Token);
        Assert.DoesNotContain(fixture.Logs.Messages, message => message.Contains(recoveryKey, StringComparison.Ordinal) || message.Contains(seeded.Token, StringComparison.Ordinal) || message.Contains(InvitationSeed.DefaultEmail, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AcceptanceRecordsADeviceSessionThatTheCookieAuthenticatesAndAuditsTheSignIn()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.78");
        _ = await InvitationFlow.CompleteAsync(fixture, session, seeded).ConfigureAwait(true);
        string cookieValue = session.CookieValue("__Host-aspiready-session")!;

        using HttpResponseMessage acknowledgment = await session.PostAsync("/api/account/recovery-key/acknowledgment", body: null).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.NoContent, acknowledgment.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            DeviceSession stored = await platform.DeviceSessions.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            AuditEntry signedIn = await platform.AuditEntries.SingleAsync(entry => entry.Action == AuditActions.SignedIn, TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(account.Id, stored.AccountId);
            Assert.Equal(TokenHasher.Hash(cookieValue), stored.TokenHash, StringComparer.Ordinal);
            Assert.Equal(43, cookieValue.Length);
            Assert.Equal(fixture.Time.GetUtcNow(), stored.CreatedAt);
            Assert.Equal(account.Id, signedIn.ActorAccountId);
            Assert.Equal(stored.Id, signedIn.SubjectId);
            Assert.Equal(44, signedIn.ClientAddressHash!.Length);
        }
    }

    [Fact]
    public async Task AcceptanceEndsTheSessionTheRequestCarriedAndIssuesANewValue()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        string previousToken = SessionToken.Generate();
        Guid otherAccountId = Guid.CreateVersion7();
        PlatformDbContext seedContext = PlatformData.Open(fixture);
        await using (seedContext.ConfigureAwait(true))
        {
            _ = seedContext.Users.Add(new Account
            {
                Id = otherAccountId,
                UserName = "previous@example.test",
                NormalizedUserName = "PREVIOUS@EXAMPLE.TEST",
                Email = "previous@example.test",
                NormalizedEmail = "PREVIOUS@EXAMPLE.TEST",
                Name = "Previous",
                Language = "en",
                Status = AccountStatus.Active,
                CreatedAt = fixture.Time.GetUtcNow(),
            });
            _ = DeviceSessionStarter.Start(seedContext, otherAccountId, userAgent: null, "hashed", fixture.Time.GetUtcNow());
            _ = await seedContext.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            _ = await seedContext.DeviceSessions.ExecuteUpdateAsync(setters => setters.SetProperty(row => row.TokenHash, SessionToken.Hash(previousToken)), TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        using ApiSession session = new(api);
        session.AddCookie("__Host-aspiready-session", previousToken);

        _ = await InvitationFlow.CompleteAsync(fixture, session, seeded).ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            DeviceSession remaining = await platform.DeviceSessions.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.NotEqual(otherAccountId, remaining.AccountId);
            Assert.NotEqual(SessionToken.Hash(previousToken), remaining.TokenHash, StringComparer.Ordinal);
            Assert.NotEqual(previousToken, session.CookieValue("__Host-aspiready-session"), StringComparer.Ordinal);
        }
    }

    [Fact]
    public async Task OptionsRequireUserVerificationAndAResidentKeyWithTheExplicitServerDomain()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        using JsonDocument document = JsonDocument.Parse(options);
        JsonElement root = document.RootElement;

        Assert.Equal("required", root.GetProperty("authenticatorSelection").GetProperty("userVerification").GetString());
        Assert.Equal("required", root.GetProperty("authenticatorSelection").GetProperty("residentKey").GetString());
        Assert.Equal("localhost", root.GetProperty("rp").GetProperty("id").GetString());
        Assert.Equal(Name, root.GetProperty("user").GetProperty("displayName").GetString());
        Assert.Equal(InvitationSeed.DefaultEmail, root.GetProperty("user").GetProperty("name").GetString());
    }

    [Fact]
    public async Task AttestationFailureWritesNothingAndTheInvitationStillExchanges()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api, clientAddress: "203.0.113.61");
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage failed = await InvitationFlow.AcceptAsync(session, Name, authenticator.Create(options, challengeOverride: "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(failed, HttpStatusCode.BadRequest, "invitation.passkeyFailed").ConfigureAwait(true);
        await AssertNothingWrittenAsync(fixture, seeded).ConfigureAwait(true);
        using ApiSession retry = new(api, clientAddress: "203.0.113.62");
        using HttpResponseMessage again = await InvitationFlow.ExchangeAsync(retry, seeded.Token).ConfigureAwait(true);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Fact]
    public async Task AnAttestationWithoutUserVerificationIsRejectedAndNothingIsWritten()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        using SoftwareAuthenticator withoutVerification = new(userVerified: false);

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, Name, withoutVerification.Create(options)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.passkeyFailed").ConfigureAwait(true);
        await AssertNothingWrittenAsync(fixture, seeded).ConfigureAwait(true);
    }

    [Fact]
    public async Task AcceptanceWithoutAnOngoingCeremonyIsRejectedAsAFailedPasskeyAndNothingIsWritten()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, Name, authenticator.Create(JsonSerializer.Serialize(new { challenge = "AAAA" }))).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.passkeyFailed").ConfigureAwait(true);
        await AssertNothingWrittenAsync(fixture, seeded).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAttestationForAnotherPendingAccountIsRejected()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage first = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        using HttpResponseMessage second = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, Name, authenticator.Create(options)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.passkeyFailed").ConfigureAwait(true);
        await AssertNothingWrittenAsync(fixture, seeded).ConfigureAwait(true);
    }

    [Theory]
    [InlineData("", "account.name.required")]
    [InlineData("   ", "account.name.required")]
    [InlineData("TooLong", "account.name.tooLong")]
    public async Task InvalidNamesAreRejectedWithTheFieldErrorBeforeThePasskeyIsConsumed(string name, string code)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string invalidName = string.Equals(name, "TooLong", StringComparison.Ordinal) ? new string('n', 101) : name;

        using HttpResponseMessage atOptions = await session.PostAsync("/api/invitations/current/passkey-creation-options", new { name = invalidName }).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        using HttpResponseMessage atAcceptance = await InvitationFlow.AcceptAsync(session, invalidName, authenticator.Create(options)).ConfigureAwait(true);

        foreach (HttpResponseMessage response in new[] { atOptions, atAcceptance })
        {
            using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, code).ConfigureAwait(true);
            Assert.Equal([code], problem.RootElement.GetProperty("errors").GetProperty("name").EnumerateArray().Select(item => item.GetString()).ToArray());
        }

        await AssertNothingWrittenAsync(fixture, seeded).ConfigureAwait(true);
    }

    [Fact]
    public async Task ANameOfExactlyOneHundredCharactersAfterTrimmingIsAccepted()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        string name = new('n', 100);

        string recoveryKey = await InvitationFlow.CompleteAsync(fixture, session, seeded, "  " + name + "  ").ConfigureAwait(true);

        Assert.NotEmpty(recoveryKey);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(name, (await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).Name);
        }
    }

    [Fact]
    public async Task TwoParallelAcceptancesCreateExactlyOneAccount()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession first = new(api, clientAddress: "203.0.113.71");
        using ApiSession second = new(api, clientAddress: "203.0.113.72");
        using SoftwareAuthenticator firstAuthenticator = new();
        using SoftwareAuthenticator secondAuthenticator = new();
        string firstCredential = await PrepareAsync(first, seeded, firstAuthenticator).ConfigureAwait(true);
        string secondCredential = await PrepareAsync(second, seeded, secondAuthenticator).ConfigureAwait(true);

        HttpResponseMessage[] responses = await Task.WhenAll(
            InvitationFlow.AcceptAsync(first, Name, firstCredential),
            InvitationFlow.AcceptAsync(second, Name, secondCredential)).ConfigureAwait(true);

        try
        {
            _ = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Created);
            HttpResponseMessage loser = Assert.Single(responses, response => response.StatusCode != HttpStatusCode.Created);
            using JsonDocument problem = await ProblemAssert.HoldsAsync(loser, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
        }
        finally
        {
            foreach (HttpResponseMessage response in responses)
            {
                response.Dispose();
            }
        }

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.Users.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(1, await platform.PlatformAdministrators.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(1, await platform.Memberships.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(1, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.InvitationAccepted, TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [Fact]
    public async Task EmailAndRolesSentByTheClientAreIgnored()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        Dictionary<string, object?> extras = new(StringComparer.Ordinal)
        {
            ["email"] = "attacker@example.test",
            ["userName"] = "attacker@example.test",
            ["roles"] = new[] { "PlatformAdministrator", "Member" },
            ["role"] = "Member",
            ["grantsPlatformAdministrator"] = false,
            ["organizationId"] = Guid.NewGuid(),
        };

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, Name, authenticator.Create(options), extraFields: extras).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Account account = await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
            Membership membership = await platform.Memberships.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

            Assert.Equal(InvitationSeed.DefaultEmail, account.Email);
            Assert.Equal(InvitationSeed.DefaultEmail, account.UserName);
            Assert.Equal(MembershipRole.Administrator, membership.Role);
            Assert.Equal(seeded.Invitation.OrganizationId, membership.OrganizationId);
            Assert.Equal(account.Id, (await platform.PlatformAdministrators.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).AccountId);
        }
    }

    [Theory]
    [InlineData(null, "es-ES,es;q=0.9,en;q=0.5", "es")]
    [InlineData(null, "fr-FR,pt;q=0.8", "pt-BR")]
    [InlineData(null, null, "en")]
    [InlineData("fr", "es", "es")]
    public async Task TheAccountLanguageComesFromThePageLocaleThenTheAcceptLanguageHeaderThenTheInvitation(string? pageLocale, string? acceptLanguage, string expected)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture, language: "en").ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();
        using HttpRequestMessage request = new(HttpMethod.Post, new Uri(AcceptancePath, UriKind.Relative))
        {
            Content = JsonContent.Create(new { name = Name, credential = authenticator.Create(options), language = pageLocale }),
        };
        request.Headers.Add(ApiSession.AntiforgeryHeader, session.CookieValue(ApiSession.AntiforgeryCookie));

        if (acceptLanguage is not null)
        {
            request.Headers.Add("Accept-Language", acceptLanguage);
        }

        using HttpResponseMessage response = await session.SendAsync(request).ConfigureAwait(true);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(expected, (await platform.Users.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).Language);
        }
    }

    [Fact]
    public async Task AcceptanceWithoutTheAntiforgeryHeaderIsRejected()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(AcceptancePath, new { name = Name, credential = "{}" }, withAntiforgery: false).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "antiforgery.invalid").ConfigureAwait(true);
        await AssertNothingWrittenAsync(fixture, seeded).ConfigureAwait(true);
    }

    [Fact]
    public async Task AcceptanceWithoutTheAcceptanceCookieIsTheGenericInvalidProblem()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        _ = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        await session.RefreshAntiforgeryAsync().ConfigureAwait(true);

        using HttpResponseMessage response = await session.PostAsync(AcceptancePath, new { name = Name, credential = "{}" }).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
    }

    [Fact]
    public async Task AnAdministratorAppearingAfterTheExchangeMakesTheAcceptanceInvalidAndWritesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        await BootstrapTestSupport.AddPlatformAdministratorAsync(fixture, TestContext.Current.CancellationToken).ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, Name, authenticator.Create(options)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.Users.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.Memberships.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(InvitationState.Pending, (await platform.Invitations.SingleAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).State);
        }
    }

    [Fact]
    public async Task ExpiryAfterTheExchangeAnswers410AndWritesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture, validity: TimeSpan.FromMinutes(20)).ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        fixture.Time.Advance(TimeSpan.FromMinutes(21));
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, Name, authenticator.Create(options)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.Gone, "invitation.expired").ConfigureAwait(true);
        await AssertNothingWrittenAsync(fixture, seeded).ConfigureAwait(true);
    }

    [Fact]
    public async Task AnEmailAlreadyUsedByAnAccountMakesTheAcceptanceInvalidAndWritesNothing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        PlatformDbContext seedContext = PlatformData.Open(fixture);
        await using (seedContext.ConfigureAwait(true))
        {
            _ = seedContext.Users.Add(new Account
            {
                Id = Guid.CreateVersion7(),
                UserName = InvitationSeed.DefaultEmail,
                NormalizedUserName = InvitationSeed.DefaultEmail.ToUpperInvariant(),
                Email = InvitationSeed.DefaultEmail,
                NormalizedEmail = InvitationSeed.DefaultEmail.ToUpperInvariant(),
                Name = "Existing",
                Language = "en",
                Status = AccountStatus.Active,
                CreatedAt = fixture.Time.GetUtcNow(),
            });
            _ = await seedContext.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(true);
        using SoftwareAuthenticator authenticator = new();

        using HttpResponseMessage response = await InvitationFlow.AcceptAsync(session, Name, authenticator.Create(options)).ConfigureAwait(true);

        using JsonDocument problem = await ProblemAssert.HoldsAsync(response, HttpStatusCode.BadRequest, "invitation.invalid").ConfigureAwait(true);
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            Assert.Equal(1, await platform.Users.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            Assert.Equal(0, await platform.Set<IdentityUserPasskey<Guid>>().CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
        }
    }

    [GeneratedRegex("^([0-9A-HJKMNP-TV-Z]{4}-){7}[0-9A-HJKMNP-TV-Z]{4}$", RegexOptions.ExplicitCapture, matchTimeoutMilliseconds: 1000)]
    private static partial Regex RecoveryKeyShape();

    private static async Task<string> PrepareAsync(ApiSession session, SeededInvitation seeded, SoftwareAuthenticator authenticator)
    {
        using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(false);
        string options = await InvitationFlow.CreateOptionsAsync(session, Name).ConfigureAwait(false);

        return authenticator.Create(options);
    }

    private static async Task AssertAccountCreatedAsync(IntegrationFixture fixture, SeededInvitation seeded, string recoveryKey, byte[] credentialId)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Account account = await platform.Users.SingleAsync(cancellationToken).ConfigureAwait(false);

            Assert.Equal(InvitationSeed.DefaultEmail, account.Email);
            Assert.True(account.EmailConfirmed);
            Assert.Equal(Name, account.Name);
            Assert.Equal("pt-BR", account.Language);
            Assert.Equal(AccountStatus.Active, account.Status);
            Assert.Null(account.PasswordHash);
            Assert.Null(account.RecoveryKeyAcknowledgedAt);
            Assert.NotEqual(recoveryKey, account.RecoveryKeyHash, StringComparer.Ordinal);
            Assert.True(TokenHasher.AreEqual(TokenHasher.Hash(recoveryKey.Replace("-", string.Empty, StringComparison.Ordinal)), account.RecoveryKeyHash));
            Assert.Equal(fixture.Time.GetUtcNow(), account.RecoveryKeyCreatedAt);

            IdentityUserPasskey<Guid> passkey = await platform.Set<IdentityUserPasskey<Guid>>().SingleAsync(cancellationToken).ConfigureAwait(false);
            Assert.Equal(account.Id, passkey.UserId);
            Assert.Equal(credentialId, passkey.CredentialId);
            Assert.True(passkey.Data.IsUserVerified);

            Assert.Equal(account.Id, (await platform.PlatformAdministrators.SingleAsync(cancellationToken).ConfigureAwait(false)).AccountId);
            Membership membership = await platform.Memberships.SingleAsync(cancellationToken).ConfigureAwait(false);
            Assert.Equal((account.Id, seeded.Invitation.OrganizationId, MembershipRole.Administrator, MembershipStatus.Active), (membership.AccountId, membership.OrganizationId, membership.Role, membership.Status));

            Invitation invitation = await platform.Invitations.SingleAsync(cancellationToken).ConfigureAwait(false);
            Assert.Equal(InvitationState.Accepted, invitation.State);
            Assert.Equal(account.Id, invitation.AcceptedByAccountId);
            Assert.Equal(fixture.Time.GetUtcNow(), invitation.AcceptedAt);

            AuditEntry audit = await platform.AuditEntries.SingleAsync(entry => entry.Action == AuditActions.InvitationAccepted, cancellationToken).ConfigureAwait(false);
            Assert.Equal(account.Id, audit.ActorAccountId);
            Assert.Equal(invitation.Id, audit.SubjectId);
            Assert.Equal(invitation.OrganizationId, audit.OrganizationId);
            Assert.NotNull(audit.ClientAddressHash);
            Assert.DoesNotContain("203.0.113.77", audit.ClientAddressHash, StringComparison.Ordinal);
            Assert.Equal(44, audit.ClientAddressHash.Length);
        }
    }

    private static void AssertSessionIssued(ApiSession session, string token)
    {
        string sessionCookie = session.LastSetCookies.Single(value => value.StartsWith("__Host-aspiready-session=", StringComparison.Ordinal));

        Assert.Contains("secure", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("httponly", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("max-age=86400", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("path=/", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("domain=", sessionCookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(token, sessionCookie, StringComparison.Ordinal);
        Assert.Contains(session.LastSetCookies, value => value.StartsWith("__Host-aspiready-invitation=", StringComparison.Ordinal) && value.Contains("expires=", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(session.LastSetCookies, value => value.StartsWith("XSRF-TOKEN=", StringComparison.Ordinal));
        Assert.Null(session.CookieValue("__Host-aspiready-invitation"));
        Assert.NotNull(session.CookieValue("__Host-aspiready-session"));
    }

    private static async Task AssertNothingWrittenAsync(IntegrationFixture fixture, SeededInvitation seeded)
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            Assert.Equal(0, await platform.Users.CountAsync(cancellationToken).ConfigureAwait(false));
            Assert.Equal(0, await platform.Set<IdentityUserPasskey<Guid>>().CountAsync(cancellationToken).ConfigureAwait(false));
            Assert.Equal(0, await platform.PlatformAdministrators.CountAsync(cancellationToken).ConfigureAwait(false));
            Assert.Equal(0, await platform.Memberships.CountAsync(cancellationToken).ConfigureAwait(false));
            Assert.Equal(0, await platform.AuditEntries.CountAsync(entry => entry.Action == AuditActions.InvitationAccepted, cancellationToken).ConfigureAwait(false));
            Invitation invitation = await platform.Invitations.SingleAsync(cancellationToken).ConfigureAwait(false);
            Assert.Equal(InvitationState.Pending, invitation.State);
            Assert.Equal(TokenHasher.Hash(seeded.Token), invitation.TokenHash);
        }
    }
}