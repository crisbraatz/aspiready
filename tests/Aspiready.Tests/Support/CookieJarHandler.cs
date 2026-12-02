using System.Net;

namespace Aspiready.Tests.Support;

internal sealed class CookieJarHandler(CookieContainer cookies, Uri address, string? clientAddress) : DelegatingHandler
{
    private const string SetCookieHeader = "Set-Cookie";

    private const string ForwardedForHeader = "X-Forwarded-For";

    private readonly List<string> _lastSetCookies = [];

    public IReadOnlyList<string> LastSetCookies => _lastSetCookies;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        string header = cookies.GetCookieHeader(address);

        if (header.Length > 0)
        {
            request.Headers.Add("Cookie", header);
        }

        if (request.Method == HttpMethod.Post)
        {
            request.Headers.Add("Origin", address.GetLeftPart(UriPartial.Authority));
        }

        if (clientAddress is not null)
        {
            request.Headers.Add(ForwardedForHeader, clientAddress);
        }

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        _lastSetCookies.Clear();

        if (response.Headers.TryGetValues(SetCookieHeader, out IEnumerable<string>? values))
        {
            foreach (string value in values)
            {
                _lastSetCookies.Add(value);
                cookies.SetCookies(address, value);
            }
        }

        return response;
    }
}