using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure;

[Trait("Category", "Integration")]
public sealed class LocalizationEndpointTests : IAsyncLifetime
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
    public async Task MultiModeListsEverySupportedLanguageAndTheDefault()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = await fixture.GetApiAsync().ConfigureAwait(true);
        using ApiSession session = new(api);

        using HttpResponseMessage response = await session.GetAsync("/api/localization").ConfigureAwait(true);
        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("multi", body.RootElement.GetProperty("mode").GetString());
        Assert.Equal("en", body.RootElement.GetProperty("defaultLanguage").GetString());
        Assert.Equal(["en", "pt-BR", "es"], body.RootElement.GetProperty("languages").EnumerateArray().Select(language => language.GetString()).ToArray());
    }

    [Fact]
    public async Task SingleModeListsOnlyTheConfiguredLanguage()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Localization:Mode"] = "single",
            ["Localization:Language"] = "pt-BR",
        });
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api);

            using HttpResponseMessage response = await session.GetAsync("/api/localization").ConfigureAwait(true);
            using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));

            Assert.Equal("single", body.RootElement.GetProperty("mode").GetString());
            Assert.Equal("pt-BR", body.RootElement.GetProperty("defaultLanguage").GetString());
            Assert.Equal(["pt-BR"], body.RootElement.GetProperty("languages").EnumerateArray().Select(language => language.GetString()).ToArray());
        }
    }
}