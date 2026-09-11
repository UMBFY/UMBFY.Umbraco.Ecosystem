namespace UMBFY.Umbraco.Hub.Persistence;

/// <summary>Resolves the durable Hub data directory under the Umbraco content root.</summary>
public static class UmbfyHubDataPaths
{
    public const string RelativeRoot = "umbraco/Data/UMBFY.Hub";

    public static string GetRoot(string contentRootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentRootPath);
        return Path.GetFullPath(Path.Combine(contentRootPath, RelativeRoot));
    }

    public static string FeedbackFile(string contentRootPath) =>
        Path.Combine(GetRoot(contentRootPath), "feedback.json");

    public static string RatingsFile(string contentRootPath) =>
        Path.Combine(GetRoot(contentRootPath), "ratings.json");

    public static string AttachmentsRoot(string contentRootPath) =>
        Path.Combine(GetRoot(contentRootPath), "attachments");

    public static string EcosystemInstallFile(string contentRootPath) =>
        Path.Combine(GetRoot(contentRootPath), "ecosystem-install.json");
}
