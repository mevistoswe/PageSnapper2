using Microsoft.Extensions.Options;
using System.Net;

namespace PageSnapper.Api.Services;

public sealed class ScreenshotUrlValidator : IScreenshotUrlValidator
{
    private readonly ScreenshotSecurityOptions _opt;
    private readonly ILogger<ScreenshotUrlValidator> _log;

    public ScreenshotUrlValidator(IOptions<ScreenshotSecurityOptions> opt, ILogger<ScreenshotUrlValidator> log)
    {
        _opt = opt.Value;
        _log = log;
    }

    public async Task<Uri> ValidateAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            throw new ArgumentException("Invalid URL.");

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Invalid URL scheme.");

        if (_opt.HttpsOnly && uri.Scheme != Uri.UriSchemeHttps)
            throw new ArgumentException("Only HTTPS is allowed.");

        var host = uri.Host;

        if (_opt.BlockPrivateNetworks)
        {
            if (SsrfGuards.IsObviouslyLocalHostname(host))
                throw new ArgumentException("Host is blocked.");

            if (IPAddress.TryParse(host, out var ipLiteral))
            {
                if (SsrfGuards.IsBlockedIp(ipLiteral))
                    throw new ArgumentException("IP is blocked.");
            }
            else
            {
                IPAddress[] addrs;
                try
                {
                    addrs = await Dns.GetHostAddressesAsync(host, ct);
                }
                catch (Exception ex)
                {
                    _log.LogWarning(ex, "DNS resolve failed for host={Host}", host);
                    throw new ArgumentException("Could not resolve host.");
                }

                if (addrs.Length == 0)
                    throw new ArgumentException("Could not resolve host.");

                if (addrs.Any(SsrfGuards.IsBlockedIp))
                    throw new ArgumentException("Host resolves to blocked network.");
            }
        }

        return uri;
    }
}
