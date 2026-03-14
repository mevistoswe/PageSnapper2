using Microsoft.AspNetCore.Mvc;
using PageSnapper.Api.Services;

namespace PageSnapper.Api.Controllers;

[ApiController]
[Route("api/screenshot")]
public sealed class ScreenshotController : ControllerBase
{
    private readonly IScreenshotService _screens;
    private readonly ILogger<ScreenshotController> _log;

    public ScreenshotController(IScreenshotService screens, ILogger<ScreenshotController> log)
    {
        _screens = screens;
        _log = log;
    }

    [HttpGet]
    [Produces("image/png")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<IActionResult> Get(
        [FromQuery] string url,
        [FromQuery] string mode = "auto",
        [FromQuery] string capture = "viewport",
        [FromQuery] bool clean = false,
        [FromQuery] int? vw = null,
        CancellationToken ct = default)
    {
        try
        {
            var rawMode = (mode ?? "auto").Trim().ToLowerInvariant();
            var resolvedMode = rawMode;

            if (rawMode == "auto")
            {
                var width = vw ?? 1365;
                resolvedMode = width < 768 ? "mobile" : "desktop";
            }

            if (resolvedMode is not ("desktop" or "mobile"))
                resolvedMode = "desktop";

            var rawCapture = (capture ?? "viewport").Trim().ToLowerInvariant();
            if (rawCapture is not ("viewport" or "fullpage"))
                return BadRequest("Invalid capture. Use 'viewport' or 'fullpage'.");

            _log.LogInformation(
                "Screenshot request url={Url} mode={Mode} capture={Capture} clean={Clean} vw={Vw}",
                url, resolvedMode, rawCapture, clean, vw);

            var bytes = await _screens.CaptureAsync(url, resolvedMode, rawCapture, clean, ct);
            return File(bytes, "image/png");
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ex.Message);
        }
        catch (OperationCanceledException)
        {
            return StatusCode(StatusCodes.Status408RequestTimeout, "Screenshot timed out.");
        }
        catch (Exception ex)
        {
            _log.LogError(ex, "Screenshot failed for {Url}", url);
            return StatusCode(StatusCodes.Status500InternalServerError, "Screenshot failed.");
        }
    }
}
