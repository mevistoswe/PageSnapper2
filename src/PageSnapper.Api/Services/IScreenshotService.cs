namespace PageSnapper.Api.Services;

public interface IScreenshotService
{
    Task<byte[]> CaptureAsync(string url, string mode, string capture, bool clean, CancellationToken ct);
}
