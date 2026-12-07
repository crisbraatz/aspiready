using System.Security.Cryptography;
using System.Text;

using Aspiready.Core.Common.Security;
using Aspiready.Core.Features.Accounts.Recovery;
using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.Extensions.DependencyInjection;

namespace Aspiready.Tests.Common.Security;

[Trait("Category", "Integration")]
public sealed class EmailAddressHasherTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheHashIsKeyedStableAndFitsTheColumn()
    {
        EmailAddressHasher hasher = await CreateAsync().ConfigureAwait(true);

        string first = await hasher.HashAsync("PERSON@EXAMPLE.TEST", TestContext.Current.CancellationToken).ConfigureAwait(true);
        string again = await hasher.HashAsync("PERSON@EXAMPLE.TEST", TestContext.Current.CancellationToken).ConfigureAwait(true);
        string other = await hasher.HashAsync("OTHER@EXAMPLE.TEST", TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(first, again);
        Assert.NotEqual(first, other, StringComparer.Ordinal);
        Assert.NotEqual(Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes("PERSON@EXAMPLE.TEST"))), first, StringComparer.Ordinal);
        Assert.DoesNotContain("PERSON", first, StringComparison.OrdinalIgnoreCase);
        Assert.True(first.Length <= AccountRecoveryConfiguration.HashMaxLength);
    }

    [Fact]
    public async Task TheEmailHashIsSeparatedFromTheClientAddressHash()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);
        InstallationSecretKey key = new(api.Services.GetRequiredService<IServiceScopeFactory>());

        string emailHash = await new EmailAddressHasher(key).HashAsync("203.0.113.9", TestContext.Current.CancellationToken).ConfigureAwait(true);
        string addressHash = await new ClientAddressHasher(key).HashAsync("203.0.113.9", TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.NotEqual(addressHash, emailHash, StringComparer.Ordinal);
    }

    [Fact]
    public async Task TheClientAddressHashIsUnchangedByTheSharedKey()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(true);
        InstallationSecretKey key = new(api.Services.GetRequiredService<IServiceScopeFactory>());
        byte[] secret = await key.GetAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);

        string hash = await new ClientAddressHasher(key).HashAsync("203.0.113.9", TestContext.Current.CancellationToken).ConfigureAwait(true);

        Assert.Equal(Convert.ToBase64String(HMACSHA256.HashData(secret, Encoding.UTF8.GetBytes("203.0.113.9"))), hash);
    }

    private static async Task<EmailAddressHasher> CreateAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(false);
        await PlatformScope.EnsureInstallationSecretAsync(api.Services, fixture.Time).ConfigureAwait(false);

        return new EmailAddressHasher(new InstallationSecretKey(api.Services.GetRequiredService<IServiceScopeFactory>()));
    }
}