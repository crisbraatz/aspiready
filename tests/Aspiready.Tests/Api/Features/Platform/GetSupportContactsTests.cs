using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

using Microsoft.Extensions.Options;

namespace Aspiready.Tests.Api.Features.Platform;

[Trait("Category", "Integration")]
public sealed class GetSupportContactsTests : IAsyncLifetime
{
    private static readonly Dictionary<string, string?> Configured = new(StringComparer.Ordinal)
    {
        ["Support:Email"] = "support@example.test",
        ["Support:Url"] = "https://help.example.test/contact",
        ["Support:Message:en"] = "We answer on weekdays.",
        ["Support:Message:pt-BR"] = "Respondemos em dias uteis.",
    };

    public async ValueTask InitializeAsync()
    {
        await IntegrationFixture.ResetSharedAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task NothingConfiguredAnswersNullsAndIsNotCached()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await session.GetAsync("/api/support?language=en").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("email").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("link").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("message").ValueKind);
    }

    [Theory]
    [InlineData("en", "We answer on weekdays.")]
    [InlineData("pt-BR", "Respondemos em dias uteis.")]
    [InlineData("es", null)]
    [InlineData("fr", "We answer on weekdays.")]
    [InlineData(null, "We answer on weekdays.")]
    public async Task MultiModeReturnsTheMessageOfTheRequestedLanguage(string? language, string? expectedMessage)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(Configured);
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);

            using JsonDocument body = await GetAsync(session, language).ConfigureAwait(true);

            Assert.Equal("support@example.test", body.RootElement.GetProperty("email").GetString());
            Assert.Equal("https://help.example.test/contact", body.RootElement.GetProperty("link").GetString());
            Assert.Equal(expectedMessage, body.RootElement.GetProperty("message").GetString());
        }
    }

    [Fact]
    public async Task SingleModeAlwaysUsesTheConfiguredLanguage()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        Dictionary<string, string?> settings = new(Configured, StringComparer.Ordinal)
        {
            ["Localization:Mode"] = "single",
            ["Localization:Language"] = "pt-BR",
        };
        ApiFactory api = fixture.CreateApi(settings);
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);

            using JsonDocument body = await GetAsync(session, "en").ConfigureAwait(true);

            Assert.Equal("Respondemos em dias uteis.", body.RootElement.GetProperty("message").GetString());
        }
    }

    [Fact]
    public async Task BlankEmailAndLinkAreReturnedAsNull()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Support:Email"] = string.Empty,
            ["Support:Url"] = string.Empty,
        });
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);

            using JsonDocument body = await GetAsync(session, "en").ConfigureAwait(true);

            Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("email").ValueKind);
            Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("link").ValueKind);
        }
    }

    [Theory]
    [InlineData("Support:Email", "not-an-email", "Support__Email")]
    [InlineData("Support:Url", "ftp://help.example.test", "Support__Url")]
    [InlineData("Support:Message:fr", "Bonjour", "Support__Message__fr")]
    public async Task InvalidSettingsStopTheApiAtStartupNamingTheKeyButNeverTheValue(string key, string value, string diagnosticKey)
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);

        OptionsValidationException failure = Assert.Throws<OptionsValidationException>(() =>
        {
            ApiFactory unexpected = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { [key] = value });
            unexpected.Dispose();
        });

        Assert.Contains(diagnosticKey, failure.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(value, failure.Message, StringComparison.Ordinal);
    }

    private static async Task<JsonDocument> GetAsync(ApiSession session, string? language)
    {
        string path = language is null ? "/api/support" : $"/api/support?language={Uri.EscapeDataString(language)}";
        using HttpResponseMessage response = await session.GetAsync(path).ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
    }
}