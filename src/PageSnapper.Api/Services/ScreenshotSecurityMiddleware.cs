using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace PageSnapper.Api.Services;

public sealed class ScreenshotSecurityMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ScreenshotSecurityOptions _opt;
    private readonly IMemoryCache _cache;

    public ScreenshotSecurityMiddleware(RequestDelegate next, IOptions<ScreenshotSecurityOptions> opt, IMemoryCache cache)
    {
        _next = next;
        _opt = opt.Value;
        _cache = cache;
    }

    public async Task Invoke(HttpContext ctx)
    {
        var path = ctx.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith("/api/screenshot", StringComparison.OrdinalIgnoreCase) || !_opt.Enabled)
        {
            await _next(ctx);
            return;
        }

        var hasValidApiKey = TryValidateApiKey(ctx);

        if (!hasValidApiKey)
        {
            var callerHost = GetCallerHost(ctx);

            if (_opt.AllowedCallers is { Count: > 0 })
            {
                if (string.IsNullOrWhiteSpace(callerHost) || !HostAllowlist.IsAllowed(callerHost, _opt.AllowedCallers))
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await ctx.Response.WriteAsync("Caller is not allowed.");
                    return;
                }
            }
            else
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                await ctx.Response.WriteAsync("Missing API key.");
                return;
            }
        }

        var id =
            (ctx.Items.TryGetValue(ScreenshotSecurityHttpContextKeys.ApiKeyName, out var keyNameObj) ? keyNameObj as string : null)
            ?? GetCallerHost(ctx)
            ?? ctx.Connection.RemoteIpAddress?.ToString()
            ?? "unknown";

        var rpm = _opt.RequestsPerMinute <= 0 ? 60 : _opt.RequestsPerMinute;

        if (!AllowRequest(id, rpm))
        {
            ctx.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            ctx.Response.Headers["Retry-After"] = "60";
            await ctx.Response.WriteAsync("Too many requests.");
            return;
        }

        await _next(ctx);
    }

    private bool TryValidateApiKey(HttpContext ctx)
    {
        if (_opt.ApiKeys is null || _opt.ApiKeys.Count == 0) return false;

        var headerName = string.IsNullOrWhiteSpace(_opt.ApiKeyHeaderName) ? "X-Api-Key" : _opt.ApiKeyHeaderName;

        if (!ctx.Request.Headers.TryGetValue(headerName, out var vals))
            return false;

        var provided = vals.FirstOrDefault()?.Trim();
        if (string.IsNullOrWhiteSpace(provided))
            return false;

        var match = _opt.ApiKeys.FirstOrDefault(k => string.Equals(k.Key, provided, StringComparison.Ordinal));
        if (match is null) return false;

        ctx.Items[ScreenshotSecurityHttpContextKeys.ApiKeyName] = match.Name;
        ctx.Items[ScreenshotSecurityHttpContextKeys.ApiKeyScopes] = match.Scopes;
        return true;
    }

    private static string? GetCallerHost(HttpContext ctx)
    {
        var origin = ctx.Request.Headers.Origin.FirstOrDefault();
        if (Uri.TryCreate(origin, UriKind.Absolute, out var o))
            return o.Host;

        var referer = ctx.Request.Headers.Referer.FirstOrDefault();
        if (Uri.TryCreate(referer, UriKind.Absolute, out var r))
            return r.Host;

        return null;
    }

    private bool AllowRequest(string id, int requestsPerMinute)
    {
        var key = "ss:rl:" + id;

        var entry = _cache.GetOrCreate(key, e =>
        {
            e.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(61);
            return new RateEntry { WindowStartUtc = DateTime.UtcNow, Count = 0 };
        })!;

        lock (entry)
        {
            var now = DateTime.UtcNow;
            if ((now - entry.WindowStartUtc) >= TimeSpan.FromMinutes(1))
            {
                entry.WindowStartUtc = now;
                entry.Count = 0;
            }

            entry.Count++;
            return entry.Count <= requestsPerMinute;
        }
    }

    private sealed class RateEntry
    {
        public DateTime WindowStartUtc;
        public int Count;
    }
}
