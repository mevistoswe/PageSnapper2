using System.Net;
using System.Net.Sockets;

namespace PageSnapper.Api.Services;

public static class SsrfGuards
{
    public static bool IsObviouslyLocalHostname(string host)
    {
        host = (host ?? string.Empty).Trim().TrimEnd('.').ToLowerInvariant();
        if (host is "localhost") return true;
        if (host.EndsWith(".local", StringComparison.Ordinal)) return true;
        if (host.EndsWith(".internal", StringComparison.Ordinal)) return true;
        return false;
    }

    public static bool IsBlockedIp(IPAddress ip)
    {
        if (IPAddress.IsLoopback(ip)) return true;

        if (ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ip.IsIPv6LinkLocal) return true;
            if (ip.IsIPv6SiteLocal) return true;

            var b = ip.GetAddressBytes();
            if ((b[0] & 0xFE) == 0xFC) return true;

            return false;
        }

        var bytes = ip.GetAddressBytes();
        var a = bytes[0];
        var b2 = bytes[1];

        if (a == 0) return true;
        if (a == 10) return true;
        if (a == 127) return true;
        if (a == 169 && b2 == 254) return true;
        if (a == 172 && b2 >= 16 && b2 <= 31) return true;
        if (a == 192 && b2 == 168) return true;
        if (a == 169 && b2 == 254 && bytes[2] == 169 && bytes[3] == 254) return true;

        return false;
    }
}
