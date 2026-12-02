using System.Net;
using System.Text.Json;

namespace Aspiready.Tests.Support;

internal static class ProblemAssert
{
    public static async Task<JsonDocument> HoldsAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        ArgumentNullException.ThrowIfNull(response);

        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));

        Assert.Equal(code, body.RootElement.GetProperty("code").GetString());
        Assert.Equal((int)status, body.RootElement.GetProperty("status").GetInt32());

        return body;
    }

    public static async Task<string> BodyWithoutTraceAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);

        using JsonDocument body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(false));
        IEnumerable<string> properties = body.RootElement.EnumerateObject()
            .Where(property => property.Name is not ("traceId" or "requestId"))
            .Select(property => $"{property.Name}={property.Value.GetRawText()}")
            .Order(StringComparer.Ordinal);

        return string.Join(';', properties);
    }
}