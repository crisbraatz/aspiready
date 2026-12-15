using System.Net.Http.Headers;

namespace Aspiready.Tests.Support;

internal static class LogoRequests
{
    public static byte[] Png(int length = 200)
    {
        return Padded([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A], length);
    }

    public static byte[] Jpeg(int length = 200)
    {
        return Padded([0xFF, 0xD8, 0xFF, 0xE0], length);
    }

    public static byte[] WebP(int length = 200)
    {
        return Padded([.. "RIFF"u8, 0x10, 0x00, 0x00, 0x00, .. "WEBP"u8], length);
    }

    public static byte[] Gif(int length = 200)
    {
        return Padded([.. "GIF89a"u8], length);
    }

    public static async Task<HttpResponseMessage> UploadAsync(SeededAccount account, Guid organizationId, byte[] content, string? ifMatch, string contentType = "image/png", bool chunked = false)
    {
        return await UploadToAsync(account, $"/api/organizations/{organizationId}/logo", content, ifMatch, contentType, chunked).ConfigureAwait(false);
    }

    public static async Task<HttpResponseMessage> UploadToAsync(SeededAccount account, string path, byte[] content, string? ifMatch, string contentType = "image/png", bool chunked = false)
    {
        ArgumentNullException.ThrowIfNull(account);
        ArgumentNullException.ThrowIfNull(content);

        using HttpRequestMessage request = new(HttpMethod.Put, new Uri(path, UriKind.Relative));
        request.Content = chunked ? new StreamContent(new MemoryStream(content)) : new ByteArrayContent(content);
        request.Content.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        string? token = account.Session.CookieValue(ApiSession.AntiforgeryCookie);

        if (token is not null)
        {
            request.Headers.Add(ApiSession.AntiforgeryHeader, token);
        }

        if (ifMatch is not null)
        {
            _ = request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        }

        return await account.Session.SendAsync(request).ConfigureAwait(false);
    }

    private static byte[] Padded(byte[] signature, int length)
    {
        byte[] content = new byte[Math.Max(length, signature.Length)];
        signature.CopyTo(content, 0);

        return content;
    }
}