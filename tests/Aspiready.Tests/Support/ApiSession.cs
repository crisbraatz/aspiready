using System.Net;
using System.Net.Http.Json;

using Aspiready.Tests.Infrastructure;

namespace Aspiready.Tests.Support;

internal sealed class ApiSession : IDisposable
{
    public const string AntiforgeryHeader = "X-XSRF-TOKEN";

    public const string AntiforgeryCookie = "XSRF-TOKEN";

    private readonly CookieContainer _cookies = new();

    private readonly CookieJarHandler _handler;

    private readonly HttpClient _client;

    public ApiSession(ApiFactory factory, string? clientAddress = null)
    {
        ArgumentNullException.ThrowIfNull(factory);

        _handler = new CookieJarHandler(_cookies, ApiFactory.PublicAddress, clientAddress);
        _client = factory.CreateDefaultClient(ApiFactory.PublicAddress, _handler);
    }

    public IReadOnlyList<string> LastSetCookies => _handler.LastSetCookies;

    public string? CookieValue(string name)
    {
        return _cookies.GetCookies(ApiFactory.PublicAddress)[name]?.Value;
    }

    public async Task<HttpResponseMessage> GetAsync(string path)
    {
        HttpResponseMessage response = await _client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken).ConfigureAwait(false);

        return response;
    }

    public async Task RefreshAntiforgeryAsync()
    {
        using HttpResponseMessage response = await GetAsync("/api/antiforgery/token").ConfigureAwait(false);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    public async Task<HttpResponseMessage> PostAsync(string path, object? body, bool withAntiforgery = true)
    {
        return await RequestAsync(HttpMethod.Post, path, body ?? new { }, withAntiforgery).ConfigureAwait(false);
    }

    public async Task<HttpResponseMessage> RequestAsync(HttpMethod method, string path, object? body = null, bool withAntiforgery = true, string? ifMatch = null)
    {
        ArgumentNullException.ThrowIfNull(method);

        using HttpRequestMessage request = new(method, new Uri(path, UriKind.Relative));

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        string? token = CookieValue(AntiforgeryCookie);

        if (withAntiforgery && token is not null)
        {
            request.Headers.Add(AntiforgeryHeader, token);
        }

        if (ifMatch is not null)
        {
            _ = request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return await _client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        return await _client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public void AddCookie(string name, string value)
    {
        _cookies.Add(ApiFactory.PublicAddress, new Cookie(name, value, "/", ApiFactory.PublicAddress.Host));
    }

    public void Dispose()
    {
        _client.Dispose();
        _handler.Dispose();
    }
}