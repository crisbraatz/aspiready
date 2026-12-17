using System.Security.Cryptography;

namespace Aspiready.Api.Infrastructure.DataProtection;

internal sealed class DataProtectionKeyMaterial : IDisposable
{
    private const int KeyIdByteLength = 8;

    private readonly byte[] _keyBytes;
    private int _disposed;

    public DataProtectionKeyMaterial(ReadOnlySpan<byte> keyBytes)
    {
        if (keyBytes.Length != DataProtectionKeyRing.KeySizeBytes)
        {
            throw new ArgumentException($"Key material must be exactly {DataProtectionKeyRing.KeySizeBytes} bytes.", nameof(keyBytes));
        }

        _keyBytes = keyBytes.ToArray();

        Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];

        try
        {
            _ = SHA256.HashData(_keyBytes, hash);
            KeyId = Convert.ToHexStringLower(hash[..KeyIdByteLength]);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(hash);
        }
    }

    public string KeyId { get; }

    public ReadOnlySpan<byte> AsSpan()
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);

        return _keyBytes;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return;
        }

        CryptographicOperations.ZeroMemory(_keyBytes);
    }
}