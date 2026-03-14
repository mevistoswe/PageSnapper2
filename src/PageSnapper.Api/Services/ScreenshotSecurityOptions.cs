namespace PageSnapper.Api.Services;

public sealed class ScreenshotSecurityOptions
{
    public bool Enabled { get; init; } = true;
    public string ApiKeyHeaderName { get; init; } = "X-Api-Key";
    public List<ApiKeyEntry> ApiKeys { get; init; } = new();
    public List<string> AllowedCallers { get; init; } = new();
    public bool HttpsOnly { get; init; } = false;
    public bool BlockPrivateNetworks { get; init; } = true;
    public int RequestsPerMinute { get; init; } = 60;
}

public sealed class ApiKeyEntry
{
    public string Name { get; init; } = string.Empty;
    public string Key { get; init; } = string.Empty;
    public List<string> Scopes { get; init; } = new();
}

public static class ScreenshotSecurityHttpContextKeys
{
    public const string ApiKeyName = "ScreenshotSecurity.ApiKeyName";
    public const string ApiKeyScopes = "ScreenshotSecurity.ApiKeyScopes";
}
