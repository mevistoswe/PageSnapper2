namespace PageSnapper.Api.Services;

public static class HostAllowlist
{
    public static bool IsAllowed(string host, IReadOnlyList<string> patterns)
    {
        if (string.IsNullOrWhiteSpace(host)) return false;
        if (patterns is null || patterns.Count == 0) return false;

        host = host.Trim().TrimEnd('.').ToLowerInvariant();

        foreach (var raw in patterns.Where(x => !string.IsNullOrWhiteSpace(x)))
        {
            var p = raw.Trim().TrimEnd('.').ToLowerInvariant();

            if (p == host)
                return true;

            if (p.StartsWith("*."))
            {
                var suffix = p[1..];
                if (host.EndsWith(suffix, StringComparison.Ordinal))
                    return true;

                var root = p[2..];
                if (host == root)
                    return true;
            }
        }

        return false;
    }
}
