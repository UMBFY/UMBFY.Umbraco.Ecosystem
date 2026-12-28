using Microsoft.Extensions.Options;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.ContentTypeEditing;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.MediaOrder.Services;

/// <summary>
/// Which files may enter the media library through Media Order (replacement and Smart Folder Import). Defers to the
/// site's own <c>Umbraco:CMS:Content</c> upload rules and to the media types that accept an extension, so a package
/// upload can never be more permissive than the native backoffice.
/// </summary>
public interface IMediaUploadPolicy
{
    /// <summary>Lower-case extension without the dot, or empty when the name has none.</summary>
    string GetExtension(string? fileName);

    /// <summary>True when the site allows uploading this extension (and it is not on the package's hard deny list).</summary>
    bool IsExtensionAllowed(string extension);

    /// <summary>Media types whose file property accepts the extension (empty when none does).</summary>
    Task<IReadOnlyList<IMediaType>> GetMediaTypesForExtensionAsync(string extension);
}

public sealed class MediaUploadPolicy : IMediaUploadPolicy
{
    // Never accepted, whatever the site configuration says: executables and server-side code.
    private static readonly HashSet<string> HardDenied = new(StringComparer.OrdinalIgnoreCase)
    {
        "exe", "dll", "bat", "cmd", "com", "msi", "sh", "ps1", "vbs", "jar", "scr",
        "ashx", "aspx", "ascx", "asmx", "axd", "config", "cshtml", "vbhtml", "xamlx", "air",
    };

    private readonly IOptionsMonitor<ContentSettings> _contentSettings;
    private readonly IMediaTypeEditingService _mediaTypeEditingService;

    public MediaUploadPolicy(IOptionsMonitor<ContentSettings> contentSettings, IMediaTypeEditingService mediaTypeEditingService)
    {
        _contentSettings = contentSettings;
        _mediaTypeEditingService = mediaTypeEditingService;
    }

    public string GetExtension(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            return string.Empty;

        string ext = Path.GetExtension(fileName.Trim());
        return string.IsNullOrEmpty(ext) ? string.Empty : ext.TrimStart('.').ToLowerInvariant();
    }

    public bool IsExtensionAllowed(string extension) =>
        !string.IsNullOrWhiteSpace(extension)
        && !HardDenied.Contains(extension)
        && _contentSettings.CurrentValue.IsFileAllowedForUpload(extension);

    public async Task<IReadOnlyList<IMediaType>> GetMediaTypesForExtensionAsync(string extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
            return [];

        PagedModel<IMediaType> result = await _mediaTypeEditingService
            .GetMediaTypesForFileExtensionAsync(extension, 0, 100)
            .ConfigureAwait(false);
        return result.Items.ToArray();
    }
}
