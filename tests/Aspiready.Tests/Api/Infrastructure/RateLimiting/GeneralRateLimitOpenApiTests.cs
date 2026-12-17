using System.Net;
using System.Text.Json;

using Aspiready.Tests.Infrastructure;
using Aspiready.Tests.Support;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

[Trait("Category", "Integration")]
public sealed class GeneralRateLimitOpenApiTests : IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(false);
        await fixture.ResetAsync().ConfigureAwait(false);
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task EveryApiOperationDocumentsTheGeneral429()
    {
        IntegrationFixture fixture = await IntegrationFixture.GetSharedAsync().ConfigureAwait(true);
        ApiFactory api = fixture.CreateApi(new Dictionary<string, string?>(StringComparer.Ordinal) { ["ApiReference:Enabled"] = "true" });
        await using (api.ConfigureAwait(true))
        {
            using ApiSession session = new(api, clientAddress: "203.0.113.120");

            using HttpResponseMessage response = await session.GetAsync("/api/openapi/v1.json").ConfigureAwait(true);

            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true));
            JsonElement paths = document.RootElement.GetProperty("paths");
            int operations = 0;

            foreach (JsonProperty path in paths.EnumerateObject())
            {
                Assert.StartsWith("/api/", path.Name, StringComparison.Ordinal);
                Assert.DoesNotContain("/api/docs", path.Name, StringComparison.Ordinal);
                Assert.DoesNotContain("/api/openapi", path.Name, StringComparison.Ordinal);

                foreach (JsonProperty operation in path.Value.EnumerateObject())
                {
                    operations++;
                    JsonElement tooMany = operation.Value.GetProperty("responses").GetProperty("429");
                    Assert.Contains("rateLimit.general", tooMany.GetProperty("description").GetString(), StringComparison.Ordinal);
                    Assert.True(tooMany.GetProperty("headers").TryGetProperty("Retry-After", out _), $"{operation.Name} {path.Name}");
                }
            }

            Assert.True(operations > 50);
        }
    }
}