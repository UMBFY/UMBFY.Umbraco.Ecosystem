using System.Globalization;
using Examine;
using Examine.Search;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.Pictures;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Cache;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Infrastructure.Examine;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>
/// Finds candidates in Umbraco's own search index, so a large library costs no more than a small one, and then checks
/// each against the live media item and the user's permissions.
/// </summary>
public sealed class UmbracoPictureLibrary : IPictureLibrary
{
    public const int MaxSuggestions = 4;
    private const int MaxCandidates = 50;

    private readonly IExamineManager _examine;
    private readonly IMediaService _media;
    private readonly IMediaTypeService _mediaTypes;
    private readonly IIdKeyMap _idKeys;
    private readonly IDataTypeService _dataTypes;
    private readonly IContentStudioAccessService _access;
    private readonly IEntityService _entities;
    private readonly AppCaches _caches;
    private readonly MediaFileManager _files;
    private readonly MediaUrlGeneratorCollection _urls;
    private readonly IShortStringHelper _strings;
    private readonly IContentTypeBaseServiceProvider _contentTypes;
    private readonly ILogger<UmbracoPictureLibrary> _logger;

    public UmbracoPictureLibrary(
        IExamineManager examine,
        IMediaService media,
        IMediaTypeService mediaTypes,
        IIdKeyMap idKeys,
        IDataTypeService dataTypes,
        IContentStudioAccessService access,
        IEntityService entities,
        AppCaches caches,
        MediaFileManager files,
        MediaUrlGeneratorCollection urls,
        IShortStringHelper strings,
        IContentTypeBaseServiceProvider contentTypes,
        ILogger<UmbracoPictureLibrary> logger)
    {
        _examine = examine ?? throw new ArgumentNullException(nameof(examine));
        _media = media ?? throw new ArgumentNullException(nameof(media));
        _mediaTypes = mediaTypes ?? throw new ArgumentNullException(nameof(mediaTypes));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _dataTypes = dataTypes ?? throw new ArgumentNullException(nameof(dataTypes));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _entities = entities ?? throw new ArgumentNullException(nameof(entities));
        _caches = caches ?? throw new ArgumentNullException(nameof(caches));
        _files = files ?? throw new ArgumentNullException(nameof(files));
        _urls = urls ?? throw new ArgumentNullException(nameof(urls));
        _strings = strings ?? throw new ArgumentNullException(nameof(strings));
        _contentTypes = contentTypes ?? throw new ArgumentNullException(nameof(contentTypes));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<PagePictureSize?> GetSizeAsync(Guid pickerDataTypeKey)
    {
        MediaPicker3Configuration? picker = await PickerAsync(pickerDataTypeKey).ConfigureAwait(false);
        return picker?.Crops?
            .Where(c => c is { Width: > 0, Height: > 0 })
            .OrderByDescending(c => (long)c.Width * c.Height)
            .Select(c => new PagePictureSize(c.Width, c.Height))
            .FirstOrDefault();
    }

    public async Task<IReadOnlyList<PagePictureSuggestion>> SuggestAsync(
        IUser user,
        Guid pickerDataTypeKey,
        IReadOnlyList<string> words,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(words);
        int[] ids = Candidates(words);
        if (ids.Length == 0 || await PickerAsync(pickerDataTypeKey).ConfigureAwait(false) is not { } picker)
            return [];

        // The index can be behind, so everything shown or decided on comes from the item itself.
        var ranked = _media.GetByIds(ids)
            .Where(m => IsPicture(m) && Accepts(picker, m))
            .Select(m => (Media: m, AltText: AltText(m)))
            .Select(m => (m.Media, m.AltText, Score: PictureMatch.Score(
                words, PictureMatch.Words(m.Media.Name ?? string.Empty, m.AltText, Tags(m.Media)))))
            .Where(m => m.Score > 0)
            .OrderByDescending(m => m.Score)
            .ThenBy(m => Array.IndexOf(ids, m.Media.Id));

        var suggestions = new List<PagePictureSuggestion>();
        foreach ((IMedia media, string altText, _) in ranked)
        {
            if (!await _access.CanBrowseMediaAsync(user, media.Key, cancellationToken).ConfigureAwait(false))
                continue;
            suggestions.Add(new PagePictureSuggestion(media.Key, media.Name ?? string.Empty, altText));
            if (suggestions.Count == MaxSuggestions)
                break;
        }

        return suggestions;
    }

    public async Task<string?> ResolveTypeAsync(
        IUser user,
        Guid pickerDataTypeKey,
        Guid mediaKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        Attempt<int> id = _idKeys.GetIdForKey(mediaKey, UmbracoObjectTypes.Media);
        return id.Success
            && _media.GetById(id.Result) is { } media
            && await PickerAsync(pickerDataTypeKey).ConfigureAwait(false) is { } picker
            && Accepts(picker, media)
            && await _access.CanBrowseMediaAsync(user, mediaKey, cancellationToken).ConfigureAwait(false)
                ? media.ContentType.Alias
                : null;
    }

    public async Task<bool> CanAddAsync(IUser user, Guid pickerDataTypeKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        return await FolderAsync(user, pickerDataTypeKey, cancellationToken).ConfigureAwait(false) is not null;
    }

    public async Task<bool> AddAsync(
        IUser user,
        Guid pickerDataTypeKey,
        Guid mediaKey,
        string name,
        byte[] content,
        string mediaType,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(user);
        ArgumentNullException.ThrowIfNull(content);
        if (_idKeys.GetIdForKey(mediaKey, UmbracoObjectTypes.Media).Success)
            return true;
        if (await FolderAsync(user, pickerDataTypeKey, cancellationToken).ConfigureAwait(false) is not { } folder)
            return false;

        IMedia media = _media.CreateMedia(name, folder, Constants.Conventions.MediaTypes.Image, user.Id);
        media.Key = mediaKey;
        using var stream = new MemoryStream(content, writable: false);
        media.SetValue(
            _files, _urls, _strings, _contentTypes, Constants.Conventions.Media.File,
            $"ai-generated-{mediaKey:N}{PictureFormat.Extension(mediaType)}", stream);
        return _media.Save(media, user.Id).Success;
    }

    /// <summary>
    /// Where a new image for this field goes: the field's start folder, or the user's own. Null when the user may not add
    /// media there or the field does not accept images.
    /// </summary>
    private async Task<int?> FolderAsync(IUser user, Guid pickerDataTypeKey, CancellationToken cancellationToken)
    {
        if (!user.AllowedSections.Contains(Constants.Applications.Media, StringComparer.OrdinalIgnoreCase)
            || await PickerAsync(pickerDataTypeKey).ConfigureAwait(false) is not { } picker
            || _mediaTypes.Get(Constants.Conventions.MediaTypes.Image) is not { } image
            || !image.CompositionPropertyTypes.Any(p => p.Alias == Constants.Conventions.Media.File)
            || !AcceptsType(picker, image.Key, image.Alias))
        {
            return null;
        }

        int[] own = user.CalculateMediaStartNodeIds(_entities, _caches) ?? [];
        int folder;
        if (picker.StartNodeId is { } key)
        {
            Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Media);
            if (!id.Success)
                return null;
            folder = id.Result;
        }
        else if (own.Contains(Constants.System.Root))
        {
            return Constants.System.Root;
        }
        else if (own.Length > 0)
        {
            folder = own[0];
        }
        else
        {
            return null;
        }

        return _media.GetById(folder) is { Trashed: false } parent
            && await _access.CanBrowseMediaAsync(user, parent.Key, cancellationToken).ConfigureAwait(false)
                ? folder
                : null;
    }

    private int[] Candidates(IReadOnlyList<string> words)
    {
        if (words.Count == 0 || !_examine.TryGetIndex(Constants.UmbracoIndexes.ExternalIndexName, out IIndex? index))
            return [];
        try
        {
            return
            [
                .. index.Searcher.CreateQuery(IndexTypes.Media)
                    .GroupedOr(SearchFields(), [.. words.Select(w => PictureMatch.Stem(w).MultipleCharacterWildcard())])
                    .Execute(new QueryOptions(0, MaxCandidates))
                    .Select(r => int.TryParse(r.Id, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ? id : 0)
                    .Where(id => id > 0),
            ];
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Without suggestions the reviewer still has the media picker.
            _logger.LogWarning(ex, "Searching the media library for pictures failed.");
            return [];
        }
    }

    /// <summary>The name, and whichever fields this site's media types have for tags and alternative text.</summary>
    private string[] SearchFields() =>
    [
        .. _mediaTypes.GetAll()
            .SelectMany(t => t.CompositionPropertyTypes)
            .Where(p => IsTags(p.PropertyEditorAlias) || PageContentFieldPlanner.IsAltTextAlias(p.Alias))
            .Select(p => p.Alias)
            .Append(UmbracoExamineFieldNames.NodeNameFieldName)
            .Distinct(StringComparer.Ordinal),
    ];

    private static bool IsTags(string editorAlias) => editorAlias == Constants.PropertyEditors.Aliases.Tags;

    private async Task<MediaPicker3Configuration?> PickerAsync(Guid dataTypeKey) =>
        (await _dataTypes.GetAsync(dataTypeKey).ConfigureAwait(false))?.ConfigurationObject as MediaPicker3Configuration;

    /// <summary>The field's own limits: allowed media types and start folder.</summary>
    private bool Accepts(MediaPicker3Configuration picker, IMedia media)
    {
        if (media.Trashed || !AcceptsType(picker, media.ContentType.Key, media.ContentType.Alias))
            return false;

        if (picker.StartNodeId is not { } folder)
            return true;
        Attempt<int> id = _idKeys.GetIdForKey(folder, UmbracoObjectTypes.Media);
        return id.Success && media.Path.Split(',').Contains(id.Result.ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal);
    }

    private static bool AcceptsType(MediaPicker3Configuration picker, Guid typeKey, string typeAlias)
    {
        string[] types = picker.Filter?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
        return types.Length == 0
            || types.Any(t => Guid.TryParse(t, out Guid key) ? key == typeKey : t.Equals(typeAlias, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsPicture(IMedia media) =>
        media.ContentType.Alias == Constants.Conventions.MediaTypes.VectorGraphicsAlias
        || media.Properties.Any(p => p.PropertyType.PropertyEditorAlias == Constants.PropertyEditors.Aliases.ImageCropper);

    private static string AltText(IMedia media) =>
        media.Properties
            .Where(p => PageContentFieldPlanner.IsAltTextAlias(p.Alias))
            .Select(p => (p.GetValue() as string)?.Trim())
            .FirstOrDefault(t => !string.IsNullOrEmpty(t)) ?? string.Empty;

    private static string Tags(IMedia media) =>
        string.Join(' ', media.Properties
            .Where(p => IsTags(p.PropertyType.PropertyEditorAlias))
            .Select(p => p.GetValue() as string));
}
