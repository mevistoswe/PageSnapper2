using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Playwright;

namespace PageSnapper.Api.Services;

public sealed class ScreenshotService : IScreenshotService
{
    private static readonly string[] CookieButtonWords =
    {
        "accept",
        "accept all",
        "agree",
        "allow",
        "allow all",
        "ok",
        "okay",
        "okej",
        "godkänn",
        "godkann",
        "acceptera",
        "jag förstår",
        "jag forstar",
        "continue"
    };

    private readonly IMemoryCache _cache;
    private readonly IScreenshotUrlValidator _validator;
    private readonly ILogger<ScreenshotService> _log;

    public ScreenshotService(IMemoryCache cache, IScreenshotUrlValidator validator, ILogger<ScreenshotService> log)
    {
        _cache = cache;
        _validator = validator;
        _log = log;
    }

    public async Task<byte[]> CaptureAsync(string url, string mode, string capture, bool clean, CancellationToken ct)
    {
        var validated = await _validator.ValidateAsync(url, ct);
        url = validated.AbsoluteUri;

        mode = (mode ?? "desktop").Trim().ToLowerInvariant();
        if (mode is not ("desktop" or "mobile"))
            mode = "desktop";

        capture = (capture ?? "viewport").Trim().ToLowerInvariant();
        if (capture is not ("viewport" or "fullpage"))
            capture = "viewport";

        var preCacheKey = $"ss:{mode}:{capture}:{clean}:{url}";
        if (_cache.TryGetValue(preCacheKey, out byte[]? cached) && cached is not null)
            return cached;

        return await RetryAsync(
            async attempt =>
            {
                var png = await CaptureOnceAsync(url, mode, capture, clean, attempt, ct);
                _cache.Set(preCacheKey, png, TimeSpan.FromMinutes(2));
                return png;
            },
            maxAttempts: 3,
            baseDelayMs: 250,
            ct);
    }

    private async Task<byte[]> CaptureOnceAsync(string url, string mode, string capture, bool clean, int attempt, CancellationToken ct)
    {
        using var playwright = await Playwright.CreateAsync();
        await using var browser = await playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
        {
            Headless = true
        });

        IBrowserContext context;
        if (mode == "mobile")
        {
            var device = playwright.Devices["iPhone 13"];
            context = await browser.NewContextAsync(device);
        }
        else
        {
            context = await browser.NewContextAsync(new BrowserNewContextOptions
            {
                ViewportSize = new ViewportSize { Width = 1365, Height = 768 },
                DeviceScaleFactor = 1
            });
        }

        await context.RouteAsync("**/*", async route =>
        {
            try
            {
                var rt = route.Request.ResourceType;
                if (rt is "websocket" or "media")
                {
                    await route.AbortAsync();
                    return;
                }

                await route.ContinueAsync();
            }
            catch
            {
                try { await route.ContinueAsync(); } catch { }
            }
        });

        try
        {
            await context.AddInitScriptAsync(@"
                () => {
                  try { history.scrollRestoration = 'manual'; } catch(e) {}
                  try {
                    const de = document.documentElement;
                    if (de) de.style.scrollBehavior = 'auto';
                  } catch(e) {}
                }
            ");

            var page = await context.NewPageAsync();
            page.SetDefaultTimeout(30_000);

            var resp = await page.GotoAsync(url, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = 45_000
            });

            var finalUrlRaw = resp?.Url ?? url;
            var finalUrl = (await _validator.ValidateAsync(finalUrlRaw, ct)).AbsoluteUri;
            var cacheKey = $"ss:{mode}:{capture}:{clean}:{finalUrl}";

            if (_cache.TryGetValue(cacheKey, out byte[]? cachedFinal) && cachedFinal is not null)
                return cachedFinal;

            await StabilizeAsync(page);

            if (clean)
            {
                await TryCleanPageAsync(page);
            }

            if (capture == "viewport")
            {
                try
                {
                    await page.EvaluateAsync(@"() => {
                        const forceTop = () => {
                          try { window.scrollTo(0,0); } catch(e) {}
                          try { document.documentElement && (document.documentElement.scrollTop = 0); } catch(e) {}
                          try { document.body && (document.body.scrollTop = 0); } catch(e) {}
                        };
                        forceTop();
                        requestAnimationFrame(forceTop);
                        setTimeout(forceTop, 120);
                        setTimeout(forceTop, 260);
                    }");
                }
                catch { }

                await page.WaitForTimeoutAsync(120);
            }

            var png = await page.ScreenshotAsync(new PageScreenshotOptions
            {
                FullPage = capture == "fullpage",
                Type = ScreenshotType.Png,
                Timeout = 30_000
            });

            _cache.Set(cacheKey, png, TimeSpan.FromMinutes(2));
            return png;
        }
        catch (Exception ex)
        {
            _log.LogError(ex,
                "Screenshot failed (attempt={Attempt}) url={Url} mode={Mode} capture={Capture} clean={Clean}",
                attempt, url, mode, capture, clean);
            throw;
        }
        finally
        {
            await context.CloseAsync();
        }
    }

    private async Task<T> RetryAsync<T>(Func<int, Task<T>> action, int maxAttempts, int baseDelayMs, CancellationToken ct)
    {
        Exception? last = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                return await action(attempt);
            }
            catch (Exception ex) when (IsTransient(ex) && attempt < maxAttempts)
            {
                last = ex;
                _log.LogWarning(ex,
                    "Screenshot transient failure. attempt={Attempt}/{Max}",
                    attempt, maxAttempts);

                var delay = baseDelayMs * attempt * attempt;
                await Task.Delay(delay, ct);
            }
        }

        throw last ?? new Exception("Screenshot failed.");
    }

    private static bool IsTransient(Exception ex)
    {
        var msg = (ex.Message ?? string.Empty).ToLowerInvariant();

        return msg.Contains("timeout")
            || msg.Contains("navigation")
            || msg.Contains("net::")
            || msg.Contains("target closed")
            || msg.Contains("page crashed")
            || msg.Contains("browser has disconnected")
            || msg.Contains("execution context was destroyed");
    }

    private static async Task StabilizeAsync(IPage page)
    {
        await page.WaitForTimeoutAsync(200);

        try
        {
            await page.EvaluateAsync(@"() => new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))");
        }
        catch { }

        try
        {
            await page.EvaluateAsync(@"async () => {
                if (document.fonts && document.fonts.ready) await document.fonts.ready;
            }");
        }
        catch { }

        await page.WaitForTimeoutAsync(100);
    }

    private async Task TryCleanPageAsync(IPage page)
    {
        try
        {
            await TryClickCookieButtonsAsync(page);
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Cookie button cleanup failed.");
        }

        try
        {
            await page.AddStyleTagAsync(new PageAddStyleTagOptions
            {
                Content = @"
[id*='cookie' i],
[class*='cookie' i],
[id*='consent' i],
[class*='consent' i],
[id*='gdpr' i],
[class*='gdpr' i],
[class*='privacy' i],
[id*='privacy' i],
iframe[src*='consent' i],
iframe[src*='cookie' i] {
    display: none !important;
    visibility: hidden !important;
    opacity: 0 !important;
    pointer-events: none !important;
}

html, body {
    overflow: auto !important;
}"
            });
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Cookie CSS cleanup failed.");
        }

        try
        {
            await page.EvaluateAsync(@"() => {
                const selectors = [
                  ""[id*='cookie' i]"",
                  ""[class*='cookie' i]"",
                  ""[id*='consent' i]"",
                  ""[class*='consent' i]"",
                  ""[id*='gdpr' i]"",
                  ""[class*='gdpr' i]"",
                  ""[class*='privacy' i]"",
                  ""[id*='privacy' i]""
                ];

                for (const sel of selectors) {
                    for (const el of document.querySelectorAll(sel)) {
                        try { el.remove(); } catch {}
                    }
                }

                try { document.documentElement.style.overflow = 'auto'; } catch {}
                try { document.body.style.overflow = 'auto'; } catch {}
            }");
        }
        catch (Exception ex)
        {
            _log.LogDebug(ex, "Cookie DOM cleanup failed.");
        }

        await page.WaitForTimeoutAsync(120);
    }

    private async Task TryClickCookieButtonsAsync(IPage page)
    {
        foreach (var word in CookieButtonWords)
        {
            try
            {
                var regex = new Regex($"^{Regex.Escape(word)}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                var button = page.GetByRole(AriaRole.Button, new() { NameRegex = regex }).First;

                if (await button.IsVisibleAsync(new LocatorIsVisibleOptions { Timeout = 250 }))
                {
                    await button.ClickAsync(new LocatorClickOptions { Timeout = 400 });
                    await page.WaitForTimeoutAsync(120);
                    return;
                }
            }
            catch { }

            try
            {
                var locator = page.Locator($"text=/^{Regex.Escape(word)}$/i").First;

                if (await locator.IsVisibleAsync(new LocatorIsVisibleOptions { Timeout = 250 }))
                {
                    await locator.ClickAsync(new LocatorClickOptions { Timeout = 400 });
                    await page.WaitForTimeoutAsync(120);
                    return;
                }
            }
            catch { }
        }
    }
}