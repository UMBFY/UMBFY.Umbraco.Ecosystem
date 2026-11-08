using UMBFY.Umbraco.MediaOrder.Persistence.Dtos;
using UMBFY.Umbraco.MediaOrder.Services;
using Xunit;

namespace UMBFY.Umbraco.MediaOrder.Tests;

public sealed class MediaMetadataCsvWriterTests
{
    [Fact]
    public void Write_IncludesHeaderAndEscapesQuotes()
    {
        var row = new MediaMetadataIndexDto
        {
            MediaKey = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
            MediaName = "Say \"hello\", world",
            MediaTypeAlias = "Image",
            Extension = "jpg",
            MimeType = "image/jpeg",
            FileSizeBytes = 1024,
            Width = 100,
            Height = 50,
            CreateDateUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
            UpdateDateUtc = new DateTime(2026, 1, 3, 3, 4, 5, DateTimeKind.Utc),
            ContentHash = "abc",
            IndexStatus = MediaIndexStatus.Indexed,
        };

        string csv = MediaMetadataCsvWriter.Write([row]);

        Assert.StartsWith(MediaMetadataCsvWriter.Header, csv, StringComparison.Ordinal);
        Assert.Contains("\"Say \"\"hello\"\", world\"", csv, StringComparison.Ordinal);
        Assert.DoesNotContain("App_Data", csv, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("wwwroot", csv, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void Escape_QuotesOnlyWhenNeeded()
    {
        Assert.Equal("plain", MediaMetadataCsvWriter.Escape("plain"));
        Assert.Equal("\"a,b\"", MediaMetadataCsvWriter.Escape("a,b"));
        Assert.Equal("\"a\"\"b\"", MediaMetadataCsvWriter.Escape("a\"b"));
        Assert.Equal(string.Empty, MediaMetadataCsvWriter.Escape(null));
    }
}
