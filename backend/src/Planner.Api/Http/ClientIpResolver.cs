using System.Net;

namespace Planner.Api.Http;

public sealed class ClientIpResolver
{
    public const string DefaultTrustedNetworks = "172.16.0.0/12,10.0.0.0/8,192.168.0.0/16,127.0.0.0/8,::1/128";
    public const string Unknown = "unknown";

    private readonly IReadOnlyList<IPNetwork> _trusted;

    public ClientIpResolver(IConfiguration configuration)
        : this((configuration["ReverseProxy:TrustedNetworks"] is { Length: > 0 } nets ? nets : DefaultTrustedNetworks)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(IPNetwork.Parse)
            .ToList())
    {
    }

    public ClientIpResolver(IReadOnlyList<IPNetwork> trusted) => _trusted = trusted;

    public string Resolve(HttpContext context) =>
        Resolve(context.Connection.RemoteIpAddress, context.Request.Headers["X-Real-IP"].FirstOrDefault());

    // X-Real-IP is honoured only when the TCP peer is our own proxy; otherwise any client could pick its throttle bucket.
    public string Resolve(IPAddress? peer, string? xRealIp)
    {
        if (peer is null)
        {
            return Unknown;
        }

        peer = Normalize(peer);
        if (_trusted.Any(n => n.Contains(peer)) && IPAddress.TryParse(xRealIp?.Trim(), out var forwarded))
        {
            return Normalize(forwarded).ToString();
        }

        return peer.ToString();
    }

    // IPv6 clients usually hold a whole /64, so a per-address bucket would be free to dodge; login throttling keeps full addresses.
    public static string RateLimitKey(string ip) =>
        IPAddress.TryParse(ip, out var address) && address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6
            ? new IPNetwork(address, 64).BaseAddress.ToString() + "/64"
            : ip;

    // A /48 is the smallest block an ISP routinely hands out, so rotating /64s inside it must not multiply the budget.
    public static string? NetworkRateLimitKey(string ip) =>
        IPAddress.TryParse(ip, out var address) && address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6
            ? new IPNetwork(address, 48).BaseAddress.ToString() + "/48"
            : null;

    private static IPAddress Normalize(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}
