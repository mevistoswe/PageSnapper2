namespace PageSnapper.Api.Services;

public interface IScreenshotUrlValidator
{
    Task<Uri> ValidateAsync(string url, CancellationToken ct);
}
