namespace UMBFY.Umbraco.MediaOrder;

public static class MediaOrderSortField
{
    public const string Name = "name";
    public const string CreateDate = "createDate";
    public const string FileSize = "umbracoBytes";

    public static IReadOnlyList<string> All { get; } =
    [
        Name,
        CreateDate,
        FileSize,
    ];

    public static bool IsAllowed(string? value) =>
        !string.IsNullOrWhiteSpace(value) && All.Contains(value, StringComparer.Ordinal);
}
