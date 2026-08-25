namespace UMBFY.Umbraco.Web;

internal static class UmbracoSqlitePath
{
    public static string? ResolveFilePath(string contentRoot, string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return null;
        }

        // Only SQLite uses |DataDirectory| / *.sqlite.db — ignore SQL Server "Data Source=server".
        if (!connectionString.Contains("|DataDirectory|", StringComparison.OrdinalIgnoreCase)
            && !connectionString.Contains(".sqlite", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        string? dataSource = connectionString
            .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .FirstOrDefault(part => part.StartsWith("Data Source=", StringComparison.OrdinalIgnoreCase));

        if (dataSource is null)
        {
            return null;
        }

        string path = dataSource["Data Source=".Length..]
            .Replace("|DataDirectory|", Path.Combine(contentRoot, "umbraco", "Data"), StringComparison.OrdinalIgnoreCase)
            .Replace('/', Path.DirectorySeparatorChar);

        return path;
    }

    public static void EnsureParentDirectory(string contentRoot, string? connectionString)
    {
        string? filePath = ResolveFilePath(contentRoot, connectionString);
        string? directory = Path.GetDirectoryName(filePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }
}
