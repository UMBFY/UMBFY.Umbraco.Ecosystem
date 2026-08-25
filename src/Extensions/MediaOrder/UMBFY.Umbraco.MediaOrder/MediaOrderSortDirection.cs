namespace UMBFY.Umbraco.MediaOrder;

public static class MediaOrderSortDirection
{
    public const string Ascending = "asc";
    public const string Descending = "desc";

    public static IReadOnlyList<string> All { get; } =
    [
        Ascending,
        Descending,
    ];

    public static bool IsAllowed(string? value) =>
        !string.IsNullOrWhiteSpace(value) && All.Contains(value, StringComparer.Ordinal);

    public static string Normalize(string? value, string fallback) =>
        IsAllowed(value) ? value! : fallback;
}
