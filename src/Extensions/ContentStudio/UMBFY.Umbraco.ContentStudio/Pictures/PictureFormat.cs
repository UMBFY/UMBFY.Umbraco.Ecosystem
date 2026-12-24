namespace UMBFY.Umbraco.ContentStudio.Pictures;

/// <summary>Recognises a picture by its first bytes. What a service says it returned is not trusted.</summary>
public static class PictureFormat
{
    public const int MaxBytes = 15_000_000;

    /// <summary>The media type, or null when the content is not a PNG, JPEG or WebP picture of an acceptable size.</summary>
    public static string? Detect(ReadOnlySpan<byte> content)
    {
        if (content.Length is < 16 or > MaxBytes)
            return null;
        if (content.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]))
            return "image/png";
        if (content.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
            return "image/jpeg";
        return content.StartsWith("RIFF"u8) && content[8..].StartsWith("WEBP"u8) ? "image/webp" : null;
    }

    public static string Extension(string mediaType) => mediaType switch
    {
        "image/png" => ".png",
        "image/jpeg" => ".jpg",
        "image/webp" => ".webp",
        _ => throw new ArgumentOutOfRangeException(nameof(mediaType), mediaType, "Unknown picture type."),
    };
}
