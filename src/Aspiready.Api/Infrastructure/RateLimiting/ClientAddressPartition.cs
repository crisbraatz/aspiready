using System.Net;
using System.Net.Sockets;

namespace Aspiready.Api.Infrastructure.RateLimiting;

internal static class ClientAddressPartition
{
    private const int Ipv6PrefixBytes = 8;

    public static string? Of(IPAddress? address)
    {
        if (address is null)
        {
            return null;
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        if (address.AddressFamily != AddressFamily.InterNetworkV6)
        {
            return address.ToString();
        }

        byte[] prefix = new byte[16];
        address.GetAddressBytes().AsSpan(0, Ipv6PrefixBytes).CopyTo(prefix);

        return $"{new IPAddress(prefix)}/64";
    }
}