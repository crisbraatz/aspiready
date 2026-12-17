extern alias ApiAssembly;

using System.Net;
using System.Security.Cryptography;

using ApiAssembly::Aspiready.Api.Infrastructure.DataProtection;

using Aspiready.Core.Features.Accounts;
using Aspiready.Core.Infrastructure.Persistence;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Api.Infrastructure;

[Trait("Category", "Integration")]
public sealed class DataProtectionTests : IAsyncLifetime
{
    private const string InvitationCookieName = "__Host-aspiready-invitation";

    private const string PlaintextKeyXml =
        "<key id=\"11111111-1111-1111-1111-111111111111\" version=\"1\">"
        + "<creationDate>2026-12-01T12:00:00Z</creationDate>"
        + "<activationDate>2026-12-01T12:00:00Z</activationDate>"
        + "<expirationDate>2027-03-01T12:00:00Z</expirationDate>"
        + "<descriptor deserializerType=\"Microsoft.AspNetCore.DataProtection.AuthenticatedEncryption.ConfigurationModel.AuthenticatedEncryptorDescriptorDeserializer, Microsoft.AspNetCore.DataProtection\">"
        + "<descriptor>"
        + "<encryption algorithm=\"AES_256_CBC\" />"
        + "<validation algorithm=\"HMACSHA256\" />"
        + "<masterKey p4:requiresEncryption=\"true\" xmlns:p4=\"http://schemas.asp.net/2015/03/dataProtection\">"
        + "<value>cGxhaW50ZXh0LW1hc3Rlci1rZXk=</value>"
        + "</masterKey>"
        + "</descriptor>"
        + "</descriptor>"
        + "</key>";

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task KeysAreStoredInThePlatformDatabase()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi();
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);

            using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
            PlatformDbContext platform = PlatformData.Open(fixture);
            await using (platform.ConfigureAwait(true))
            {
                Assert.True(await platform.DataProtectionKeys.CountAsync(TestContext.Current.CancellationToken).ConfigureAwait(true) >= 1);
            }
        }
    }

    [Fact]
    public async Task ACookieIssuedByOneInstanceIsAcceptedByAnotherInstanceSharingTheKeyRing()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory first = fixture.CreateApi();
        await using (first.ConfigureAwait(true))
        {
            using ApiSession firstSession = new(first);
            using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(firstSession, seeded.Token).ConfigureAwait(true);
            string cookie = firstSession.CookieValue(InvitationCookieName)!;

            ApiFactory second = fixture.CreateApi();
            await using (second.ConfigureAwait(true))
            {
                using ApiSession secondSession = new(second);
                secondSession.AddCookie(InvitationCookieName, cookie);

                using HttpResponseMessage current = await secondSession.GetAsync("/api/invitations/current").ConfigureAwait(true);

                Assert.Equal(HttpStatusCode.OK, current.StatusCode);
            }
        }
    }

    [Fact]
    public async Task StoredKeyXmlIsEncryptedWithAesGcmAndContainsNoMasterKey()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi();
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);
            using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(session, seeded.Token).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);

            List<string> storedXmls = await LoadStoredKeyXmlsAsync(fixture).ConfigureAwait(true);

            Assert.NotEmpty(storedXmls);
            Assert.All(storedXmls, static xml =>
            {
                Assert.Contains("<encryptedSecret", xml, StringComparison.Ordinal);
                Assert.Contains(nameof(AesGcmXmlDecryptor), xml, StringComparison.Ordinal);
                Assert.Contains("<encryptedKey version=\"1\"", xml, StringComparison.Ordinal);
                Assert.DoesNotContain("<masterKey", xml, StringComparison.OrdinalIgnoreCase);
                Assert.DoesNotContain("masterKey", xml, StringComparison.OrdinalIgnoreCase);
            });
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-base64")]
    public async Task StartupFailsClosedWhenKeyEncryptionKeyIsMissingOrInvalid(string invalidKeyEncryptionKey)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> overrides = new(StringComparer.Ordinal)
        {
            ["DataProtection:KeyEncryptionKey"] = invalidKeyEncryptionKey,
        };

        ApiFactory api = new(fixture, overrides);
        await using (api.ConfigureAwait(true))
        {
            OptionsValidationException exception = Assert.Throws<OptionsValidationException>(() => api.Server);

            Assert.Contains("DataProtection:KeyEncryptionKey", exception.Message, StringComparison.Ordinal);

            if (!string.IsNullOrEmpty(invalidKeyEncryptionKey))
            {
                Assert.DoesNotContain(invalidKeyEncryptionKey, exception.Message, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public async Task StrictModeRejectsPlaintextKeyInsertedIntoDatabase()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(true))
        {
            _ = platform.DataProtectionKeys.Add(new DataProtectionKey
            {
                FriendlyName = "plaintext-key",
                Xml = PlaintextKeyXml,
            });
            _ = await platform.SaveChangesAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        }

        ApiFactory api = fixture.CreateApi();
        await using (api.ConfigureAwait(true))
        {
            IKeyManager keyManager = api.Services.GetRequiredService<IKeyManager>();
            IDataProtectionProvider provider = api.Services.GetRequiredService<IDataProtectionProvider>();

            _ = Assert.Throws<CryptographicException>(keyManager.GetAllKeys);
            _ = Assert.Throws<CryptographicException>(() => provider.CreateProtector("StrictModeCheck").Protect("payload"));
        }
    }

    [Fact]
    public async Task RotatingMasterKeyKeepsExistingTotpSecretAndCookiesReadableAndEncryptsNewKeysWithNewPrimary()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        SeededInvitation seeded = await InvitationSeed.InstallerAsync(fixture).ConfigureAwait(true);
        string firstKey = GenerateKey();
        string secondKey = GenerateKey();
        string firstKeyId = ComputeKeyId(firstKey);
        string secondKeyId = ComputeKeyId(secondKey);

        Guid accountId;
        string totpKey;
        string invitationCookie;

        ApiFactory firstApi = fixture.CreateApi(CreateKeyOverrides(firstKey, string.Empty));
        await using (firstApi.ConfigureAwait(true))
        {
            accountId = await PlatformScope.CreateAccountAsync(firstApi.Services).ConfigureAwait(true);
            totpKey = await ResetAuthenticatorKeyAsync(firstApi.Services, accountId).ConfigureAwait(true);

            using ApiSession firstSession = new(firstApi);
            using HttpResponseMessage exchange = await InvitationFlow.ExchangeAsync(firstSession, seeded.Token).ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.OK, exchange.StatusCode);
            invitationCookie = firstSession.CookieValue(InvitationCookieName)!;
        }

        ApiFactory secondApi = fixture.CreateApi(CreateKeyOverrides(secondKey, firstKey));
        await using (secondApi.ConfigureAwait(true))
        {
            Assert.Equal(totpKey, await ReadAuthenticatorKeyAsync(secondApi.Services, accountId).ConfigureAwait(true));

            using ApiSession secondSession = new(secondApi);
            secondSession.AddCookie(InvitationCookieName, invitationCookie);
            using HttpResponseMessage current = await secondSession.GetAsync("/api/invitations/current").ConfigureAwait(true);
            Assert.Equal(HttpStatusCode.OK, current.StatusCode);

            IKeyManager keyManager = secondApi.Services.GetRequiredService<IKeyManager>();
            DateTimeOffset now = fixture.Time.GetUtcNow();
            _ = keyManager.CreateNewKey(now, now.AddDays(90));

            List<string> storedXmls = await LoadStoredKeyXmlsAsync(fixture).ConfigureAwait(true);
            Assert.True(storedXmls.Count >= 2);
            Assert.Contains($"keyId=\"{secondKeyId}\"", storedXmls[^1], StringComparison.Ordinal);
            Assert.DoesNotContain($"keyId=\"{firstKeyId}\"", storedXmls[^1], StringComparison.Ordinal);
        }

        ApiFactory thirdApi = fixture.CreateApi(CreateKeyOverrides(secondKey, string.Empty));
        await using (thirdApi.ConfigureAwait(true))
        {
            _ = await Assert.ThrowsAnyAsync<CryptographicException>(() => ReadAuthenticatorKeyAsync(thirdApi.Services, accountId)).ConfigureAwait(true);
        }
    }

    private static string GenerateKey()
    {
        byte[] keyBytes = RandomNumberGenerator.GetBytes(DataProtectionKeyRing.KeySizeBytes);
        keyBytes[0] |= 1;

        return Convert.ToBase64String(keyBytes);
    }

    private static string ComputeKeyId(string encodedKey)
    {
        using DataProtectionKeyMaterial material = new(Convert.FromBase64String(encodedKey));

        return material.KeyId;
    }

    private static Dictionary<string, string?> CreateKeyOverrides(string primaryKey, string previousKeys)
    {
        return new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["DataProtection:KeyEncryptionKey"] = primaryKey,
            ["DataProtection:PreviousKeyEncryptionKeys"] = previousKeys,
        };
    }

    private static async Task<List<string>> LoadStoredKeyXmlsAsync(IntegrationFixture fixture)
    {
        PlatformDbContext platform = PlatformData.Open(fixture);
        await using (platform.ConfigureAwait(false))
        {
            return await platform.DataProtectionKeys
                .OrderBy(static key => key.Id)
                .Select(static key => key.Xml ?? string.Empty)
                .ToListAsync(TestContext.Current.CancellationToken)
                .ConfigureAwait(false);
        }
    }

    private static async Task<string> ResetAuthenticatorKeyAsync(IServiceProvider services, Guid accountId)
    {
        return await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();
            Account account = (await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!;
            IdentityResult reset = await users.ResetAuthenticatorKeyAsync(account).ConfigureAwait(false);
            Assert.True(reset.Succeeded);

            return (await users.GetAuthenticatorKeyAsync(account).ConfigureAwait(false))!;
        }).ConfigureAwait(false);
    }

    private static async Task<string?> ReadAuthenticatorKeyAsync(IServiceProvider services, Guid accountId)
    {
        return await PlatformScope.RunAsync(services, async provider =>
        {
            UserManager<Account> users = provider.GetRequiredService<UserManager<Account>>();

            return await users.GetAuthenticatorKeyAsync((await users.FindByIdAsync(accountId.ToString()).ConfigureAwait(false))!).ConfigureAwait(false);
        }).ConfigureAwait(false);
    }
}