using Planner.Api.Http;

namespace Planner.IntegrationTests;

public sealed class ClientIpResolverRateLimitKeyTests
{
    [Fact]
    public void RateLimitKey_SameIpv6Slash64_SameKey()
    {
        ClientIpResolver.RateLimitKey("2001:db8::1").Should().Be(ClientIpResolver.RateLimitKey("2001:db8::2"));
    }

    [Fact]
    public void RateLimitKey_DifferentIpv6Slash64_DifferentKey()
    {
        ClientIpResolver.RateLimitKey("2001:db8:0:1::1").Should().NotBe(ClientIpResolver.RateLimitKey("2001:db8:0:2::1"));
    }

    [Fact]
    public void RateLimitKey_Ipv4_Unchanged()
    {
        ClientIpResolver.RateLimitKey("198.51.100.7").Should().Be("198.51.100.7");
    }
}
