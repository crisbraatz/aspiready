using Amazon.S3.Model;

namespace Aspiready.Core.Infrastructure.Storage;

public sealed class StoredObject(GetObjectResponse response) : IDisposable
{
    public Stream Content => response.ResponseStream;

    public string ContentType => response.Headers.ContentType;

    public long Length => response.ContentLength;

    public void Dispose()
    {
        response.Dispose();
    }
}