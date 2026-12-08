namespace Aspiready.Core.Infrastructure.Storage;

public sealed class ObjectStorageUnavailableException : Exception
{
    public ObjectStorageUnavailableException()
    {
    }

    public ObjectStorageUnavailableException(string message)
        : base(message)
    {
    }

    public ObjectStorageUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}