extern alias ApiAssembly;

using System.Net;

using ApiAssembly::Aspiready.Api.Infrastructure.RateLimiting;

namespace Aspiready.Tests.Api.Infrastructure.RateLimiting;

public sealed class ClientAddressPartitionTests
{
    [Fact]
    [Trait("Category", "Unit")]
    public void AMissingAddressHasNoPartition()
    {
        Assert.Null(ClientAddressPartition.Of(address: null));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void IPv4AddressesKeepTheirFullValue()
    {
        Assert.Equal("203.0.113.9", ClientAddressPartition.Of(IPAddress.Parse("203.0.113.9")));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void AnIPv4MappedIPv6AddressEqualsItsIPv4Address()
    {
        Assert.Equal(ClientAddressPartition.Of(IPAddress.Parse("203.0.113.9")), ClientAddressPartition.Of(IPAddress.Parse("::ffff:203.0.113.9")));
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void IPv6AddressesInOneSlash64ShareAPartition()
    {
        string? first = ClientAddressPartition.Of(IPAddress.Parse("2001:db8:1:2::1"));
        string? second = ClientAddressPartition.Of(IPAddress.Parse("2001:db8:1:2:ffff:ffff:ffff:ffff"));

        Assert.Equal(first, second);
        Assert.Equal("2001:db8:1:2::/64", first);
    }

    [Fact]
    [Trait("Category", "Unit")]
    public void IPv6AddressesInDifferentSlash64NetworksHaveDifferentPartitions()
    {
        Assert.NotEqual(ClientAddressPartition.Of(IPAddress.Parse("2001:db8:1:2::1")), ClientAddressPartition.Of(IPAddress.Parse("2001:db8:1:3::1")), StringComparer.Ordinal);
    }
}