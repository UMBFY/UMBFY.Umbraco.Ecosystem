using System.Globalization;
using System.Text;
using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;

namespace UMBFY.Umbraco.MediaOrder.Services;

/// <summary>Builds metadata CSV payloads without storage paths.</summary>
internal static class MediaMetadataCsvWriter
{
    public const string Header =
        "MediaKey,Name,MediaTypeAlias,Extension,MimeType,FileSizeBytes,Width,Height,CreateDateUtc,UpdateDateUtc,ContentHash,IndexStatus";

    public static string Write(IEnumerable<MediaMetadataIndexDto> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        StringBuilder sb = new();
        sb.AppendLine(Header);

        foreach (MediaMetadataIndexDto row in rows)
        {
            sb.Append(Escape(row.MediaKey.ToString("D")));
            sb.Append(',');
            sb.Append(Escape(row.MediaName));
            sb.Append(',');
            sb.Append(Escape(row.MediaTypeAlias));
            sb.Append(',');
            sb.Append(Escape(row.Extension));
            sb.Append(',');
            sb.Append(Escape(row.MimeType));
            sb.Append(',');
            sb.Append(Escape(FormatLong(row.FileSizeBytes)));
            sb.Append(',');
            sb.Append(Escape(FormatInt(row.Width)));
            sb.Append(',');
            sb.Append(Escape(FormatInt(row.Height)));
            sb.Append(',');
            sb.Append(Escape(FormatDate(row.CreateDateUtc)));
            sb.Append(',');
            sb.Append(Escape(FormatDate(row.UpdateDateUtc)));
            sb.Append(',');
            sb.Append(Escape(row.ContentHash));
            sb.Append(',');
            sb.Append(Escape(row.IndexStatus));
            sb.AppendLine();
        }

        return sb.ToString();
    }

    internal static string Escape(string? value)
    {
        if (string.IsNullOrEmpty(value))
            return string.Empty;

        // Spreadsheet formula injection: user-supplied names such as "=HYPERLINK(...)" must stay text.
        if (value[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
            value = "'" + value;

        bool needsQuotes =
            value.Contains(',')
            || value.Contains('"')
            || value.Contains('\r')
            || value.Contains('\n');

        string escaped = value.Replace("\"", "\"\"", StringComparison.Ordinal);
        return needsQuotes ? $"\"{escaped}\"" : escaped;
    }

    private static string FormatLong(long? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static string FormatInt(int? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static string FormatDate(DateTime value) =>
        DateTime.SpecifyKind(value, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);
}
