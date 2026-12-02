namespace Aspiready.Core.Common.Email;

public sealed class TransientEmailDeliveryException : Exception
{
    public TransientEmailDeliveryException()
    {
    }

    public TransientEmailDeliveryException(string message)
        : base(message)
    {
    }

    public TransientEmailDeliveryException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}