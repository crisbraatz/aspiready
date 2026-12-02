namespace Aspiready.Core.Common.Email;

public sealed class PermanentEmailDeliveryException : Exception
{
    public PermanentEmailDeliveryException()
    {
    }

    public PermanentEmailDeliveryException(string message)
        : base(message)
    {
    }

    public PermanentEmailDeliveryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}