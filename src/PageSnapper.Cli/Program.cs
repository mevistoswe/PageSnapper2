using System.Net.Http.Headers;

if (args.Length == 0)
{
    Console.WriteLine("Usage:");
    Console.WriteLine("  pagesnapper <url> [output.png] [apiBaseUrl] [apiKey]");
    Console.WriteLine();
    Console.WriteLine("Example:");
    Console.WriteLine("  pagesnapper https://example.com shot.png https://localhost:5001 change-me");
    return;
}

var targetUrl = args[0];
var outputPath = args.Length > 1 ? args[1] : "shot.png";
var apiBaseUrl = args.Length > 2 ? args[2] : "https://localhost:5001";
var apiKey = args.Length > 3 ? args[3] : "change-me";

var endpoint = $"{apiBaseUrl.TrimEnd('/')}/api/screenshot?url={Uri.EscapeDataString(targetUrl)}&mode=desktop&capture=viewport";

using var handler = new HttpClientHandler
{
    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
};
using var client = new HttpClient(handler);
client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("image/png"));
client.DefaultRequestHeaders.Add("X-Api-Key", apiKey);

var response = await client.GetAsync(endpoint);
if (!response.IsSuccessStatusCode)
{
    var error = await response.Content.ReadAsStringAsync();
    Console.Error.WriteLine($"Request failed: {(int)response.StatusCode} {response.ReasonPhrase}");
    if (!string.IsNullOrWhiteSpace(error))
        Console.Error.WriteLine(error);
    Environment.ExitCode = 1;
    return;
}

await using var input = await response.Content.ReadAsStreamAsync();
await using var output = File.Create(outputPath);
await input.CopyToAsync(output);

Console.WriteLine($"Saved screenshot to {Path.GetFullPath(outputPath)}");
