namespace Aspiready.Core.Common.Images;

public static class ImageContent
{
    private const int ChunkSize = 16 * 1024;

    public static async Task<byte[]> ReadBoundedAsync(Stream source, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(source);

        using MemoryStream buffer = new();
        byte[] chunk = new byte[ChunkSize];

        while (buffer.Length <= ImageFormat.MaxBytes)
        {
            int read = await source.ReadAsync(chunk, cancellationToken).ConfigureAwait(false);

            if (read == 0)
            {
                break;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
        }

        return buffer.ToArray();
    }
}