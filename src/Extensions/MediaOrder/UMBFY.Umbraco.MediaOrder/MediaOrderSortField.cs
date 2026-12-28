namespace UMBFY.Umbraco.MediaOrder;

public static class MediaOrderSortField
{
    public const string Name = "name";
    public const string CreateDate = "createDate";
    public const string UpdateDate = "updateDate";
    public const string FileSize = "umbracoBytes";
    public const string Width = "umbracoWidth";
    public const string Height = "umbracoHeight";
    public const string Resolution = "resolution";
    public const string Extension = "umbracoExtension";
    public const string MediaType = "mediaType";
    public const string Manual = "manual";

    /// <summary>Fields the list-view decorator handles without requiring the metadata index.</summary>
    public static IReadOnlyList<string> NativeExtended { get; } =
    [
        Name,
        CreateDate,
        UpdateDate,
        FileSize,
    ];

    /// <summary>Fields that require the package metadata index for correct server-side ordering.</summary>
    public static IReadOnlyList<string> IndexBacked { get; } =
    [
        Width,
        Height,
        Resolution,
        Extension,
        MediaType,
        Manual,
    ];

    public static IReadOnlyList<string> All { get; } =
    [
        Name,
        CreateDate,
        UpdateDate,
        FileSize,
        Width,
        Height,
        Resolution,
        Extension,
        MediaType,
        Manual,
    ];

    public static bool IsAllowed(string? value) =>
        !string.IsNullOrWhiteSpace(value) && All.Contains(value, StringComparer.Ordinal);

    public static bool IsNativeExtended(string? value) =>
        !string.IsNullOrWhiteSpace(value) && NativeExtended.Contains(value, StringComparer.OrdinalIgnoreCase);

    public static bool IsIndexBacked(string? value) =>
        !string.IsNullOrWhiteSpace(value) && IndexBacked.Contains(value, StringComparer.OrdinalIgnoreCase);
}
