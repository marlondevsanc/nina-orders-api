namespace Nina.Infrastructure.Persistence.Repositories;

internal static class LikePattern
{
    public static string Contains(string term)
    {
        var normalized = term.Trim();
        var escaped = normalized
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);

        return $"%{escaped}%";
    }
}
