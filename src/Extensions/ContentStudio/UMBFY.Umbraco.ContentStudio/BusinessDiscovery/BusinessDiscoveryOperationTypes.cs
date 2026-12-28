namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public static class BusinessDiscoveryOperationTypes
{
    public const string Set = "set";
    public const string Append = "append";
    public const string ClearMissing = "clear-missing";

    public static readonly HashSet<string> All = new(StringComparer.Ordinal)
    {
        Set,
        Append,
        ClearMissing,
    };
}