using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.StarterSites.Showcase;

/// <summary>Whether a site has the showcase, and whether the package has gained pages since it was installed.</summary>
public sealed record ShowcaseStatus(bool Installed, int Pages, int MissingPages, string? Version);

public sealed record ShowcaseInstallResult(
    bool Success,
    Guid? RootKey,
    int PagesCreated,
    int MediaCreated,
    IReadOnlyList<string> Warnings,
    string? Error = null)
{
    public static ShowcaseInstallResult Failed(string error) => new(false, null, 0, 0, [], error);
}

public sealed record ShowcaseRemovalResult(bool Success, int PagesRemoved, string? Error = null);

/// <summary>Installs, refreshes and removes the Component Showcase for one website.</summary>
public interface IShowcaseInstaller
{
    ShowcaseStatus Status(Guid homeKey);

    Task<ShowcaseInstallResult> InstallAsync(Guid homeKey, int userId, CancellationToken cancellationToken = default);

    Task<ShowcaseRemovalResult> RemoveAsync(Guid homeKey, int userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Writes the plan <see cref="ShowcaseBlueprintBuilder"/> produced into one site, and nothing else. Two rules carry
/// the whole design: the installer records every node it creates against the site, and it never writes to a node it
/// did not create. So installing twice adds only what is missing, a customer's edits to a demonstration page are
/// safe from the next install, and removal deletes exactly the recorded nodes and leaves the website untouched.
/// </summary>
public sealed class ShowcaseInstaller : IShowcaseInstaller
{
    private const string FolderMediaType = "Folder";
    private const string VectorMediaType = "umbracoMediaVectorGraphics";

    /// <summary>Bumped when the generator's output changes shape; recorded so a site can say it is behind.</summary>
    internal const string GeneratorVersion = "showcase-v1";

    private readonly IShowcaseBlueprintBuilder _builder;
    private readonly IStarterSiteCatalog _catalog;
    private readonly IBuiltInThemes _themes;
    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly IContentService _content;
    private readonly IMediaService _media;
    private readonly MediaFileManager _mediaFiles;
    private readonly MediaUrlGeneratorCollection _mediaUrlGenerators;
    private readonly IShortStringHelper _shortStrings;
    private readonly IContentTypeBaseServiceProvider _contentTypeProvider;
    private readonly IKeyValueService _keyValues;
    private readonly IIdKeyMap _idKeys;
    private readonly IDocumentUrlService _urls;
    private readonly ICoreScopeProvider _scopes;
    private readonly ILogger<ShowcaseInstaller> _logger;
    private readonly TimeProvider _time;

    public ShowcaseInstaller(
        IShowcaseBlueprintBuilder builder,
        IStarterSiteCatalog catalog,
        IBuiltInThemes themes,
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        IContentService content,
        IMediaService media,
        MediaFileManager mediaFiles,
        MediaUrlGeneratorCollection mediaUrlGenerators,
        IShortStringHelper shortStrings,
        IContentTypeBaseServiceProvider contentTypeProvider,
        IKeyValueService keyValues,
        IIdKeyMap idKeys,
        IDocumentUrlService urls,
        ICoreScopeProvider scopes,
        ILogger<ShowcaseInstaller> logger,
        TimeProvider? time = null)
    {
        _builder = builder;
        _catalog = catalog;
        _themes = themes;
        _contentTypes = contentTypes;
        _dataTypes = dataTypes;
        _content = content;
        _media = media;
        _mediaFiles = mediaFiles;
        _mediaUrlGenerators = mediaUrlGenerators;
        _shortStrings = shortStrings;
        _contentTypeProvider = contentTypeProvider;
        _keyValues = keyValues;
        _idKeys = idKeys;
        _urls = urls;
        _scopes = scopes;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    /// <summary>One record per site, so two websites keep two showcases without either knowing about the other.</summary>
    internal static string RecordKey(Guid homeKey) => "UMBFY.StarterKit.Showcase." + homeKey.ToString("N");

    public ShowcaseStatus Status(Guid homeKey)
    {
        ShowcaseRecord? record = Read(homeKey);
        if (record is null)
        {
            return new ShowcaseStatus(false, 0, 0, null);
        }

        int live = record.Pages.Count(k => ContentByKey(k) is not null);
        int planned = _builder.Build().Pages.SelectMany(p => p.SelfAndDescendants()).Count();
        return new ShowcaseStatus(live > 0, live, Math.Max(0, planned - live), record.Version);
    }

    public async Task<ShowcaseInstallResult> InstallAsync(Guid homeKey, int userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ContentByKey(homeKey) is not { } home)
        {
            return ShowcaseInstallResult.Failed("That website could not be found.");
        }

        if (!string.Equals(home.ContentType.Alias, SiteBuilderAliases.HomeDocumentType, StringComparison.Ordinal))
        {
            return ShowcaseInstallResult.Failed("The showcase is installed on a website's home page.");
        }

        // Nothing missing means nothing to write: answer without opening a write transaction, so a second call
        // right after the first does not contend with the cache work the first one left running.
        ShowcaseStatus status = Status(homeKey);
        ShowcaseRecord record = Read(homeKey) ?? new ShowcaseRecord(GeneratorVersion, null, [], []);
        if (status.Installed && status.MissingPages == 0)
        {
            return new ShowcaseInstallResult(true, record.Pages.Count > 0 ? record.Pages[0] : null, 0, 0, []);
        }

        ShowcasePlan plan = _builder.Build();
        UmbracoBlueprintSchema schema = await UmbracoBlueprintSchema.LoadAsync(_contentTypes, _dataTypes).ConfigureAwait(false);
        BlueprintReferences refs = new(home.Name ?? "This website", _time.GetLocalNow().DateTime);
        BlueprintValueConverter converter = new(schema, refs);

        List<Guid> pages = [.. record.Pages];
        List<Guid> mediaKeys = [.. record.Media];
        int pagesCreated = 0;
        int mediaCreated = 0;

        Guid? branchRoot = null;
        ShowcaseInstallResult result;
        try
        {
            using ICoreScope scope = _scopes.CreateCoreScope();

            // Media first: a page's blocks refer to it. Existing items are reused by name, so a second install
            // does not fill the library with copies.
            IMedia? folder = record.MediaFolder is { } key ? MediaByKey(key) : null;
            if (plan.Media.Count > 0 && folder is null)
            {
                folder = _media.CreateMedia(MediaFolderName(home), Constants.System.Root, FolderMediaType, userId);
                _media.Save(folder, userId);
                mediaKeys.Add(folder.Key);
            }

            IReadOnlyDictionary<string, string> themeVars = ThemeVariables(home);
            foreach (BlueprintMedia item in plan.Media)
            {
                IMedia? existing = folder is null ? null : _media.GetPagedChildren(folder.Id, 0, 500, out _)
                    .FirstOrDefault(m => string.Equals(m.Name, item.Name, StringComparison.Ordinal));
                if (existing is not null)
                {
                    refs.Media[item.Ref] = existing.Key;
                    continue;
                }

                if (_catalog.Template(item.Template) is not { } template)
                {
                    refs.Warnings.Add($"Demonstration image '{item.Ref}' was skipped: template '{item.Template}' is missing.");
                    continue;
                }

                IMedia created = _media.CreateMedia(item.Name, folder!, VectorMediaType, userId);
                using MemoryStream stream = new(Encoding.UTF8.GetBytes(SvgTemplates.Render(template, themeVars, item.Variables)));
                created.SetValue(_mediaFiles, _mediaUrlGenerators, _shortStrings, _contentTypeProvider,
                    Constants.Conventions.Media.File, item.Ref + ".svg", stream);
                _media.Save(created, userId);
                refs.Media[item.Ref] = created.Key;
                mediaKeys.Add(created.Key);
                mediaCreated++;
            }

            // Pages: parents before children, and a page that already exists is left exactly as the customer
            // left it — only its key is remembered, so its children can still be added beneath it.
            List<(BlueprintPage Page, IContent Content, bool IsNew)> touched = [];
            foreach (BlueprintPage page in plan.Pages)
            {
                CreatePage(page, home.Id, userId, record, refs, touched);
            }

            foreach ((BlueprintPage page, IContent content, bool isNew) in touched)
            {
                if (!isNew)
                {
                    continue;
                }

                ApplyValues(page, content, schema, converter, refs);
                _content.Save(content, userId);
                pages.Add(content.Key);
                pagesCreated++;
            }

            List<IContent> published = [];
            foreach ((BlueprintPage page, IContent content, bool isNew) in touched)
            {
                if (!isNew)
                {
                    continue;
                }

                if (_content.Publish(content, ["*"], userId).Success)
                {
                    published.Add(content);
                }
                else
                {
                    refs.Warnings.Add($"'{page.Name}' was created but not published.");
                }
            }

            // Publishing through IContentService does not write the routing table that IDocumentUrlService owns,
            // so a page published this way answers 404 until the next full rebuild. Register the segments here.
            if (published.Count > 0)
            {
                await _urls.CreateOrUpdateUrlSegmentsAsync(published).ConfigureAwait(false);
                branchRoot = published[0].Key;
            }

            Write(homeKey, new ShowcaseRecord(GeneratorVersion, folder?.Key, pages.Distinct().ToArray(), mediaKeys.Distinct().ToArray()));
            scope.Complete();
            result = new ShowcaseInstallResult(true, touched.Count > 0 ? touched[0].Content.Key : null, pagesCreated, mediaCreated, refs.Warnings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "The Component Showcase could not be installed for {Home}.", homeKey);
            return ShowcaseInstallResult.Failed("The showcase could not be installed: " + ex.Message);
        }

        // Writing the rows is only half of it: the router answers from a cache of them, which stays stale
        // until something refreshes it, so a freshly published branch answers 404 until the next restart.
        // This runs after the write scope has closed: asked for inside it, the branch walk waits on the
        // write lock the scope still holds and the install never finishes.
        if (branchRoot is { } root)
        {
            try
            {
                await _urls.CreateOrUpdateUrlSegmentsWithDescendantsAsync(root).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // The pages are installed either way; only their URLs are late. Say so rather than fail.
                _logger.LogWarning(ex, "The Component Showcase URLs could not be refreshed for {Home}.", homeKey);
                return result with { Warnings = [.. result.Warnings, "The pages were installed, but their addresses will only work after the next restart."] };
            }
        }

        return result;
    }

    public async Task<ShowcaseRemovalResult> RemoveAsync(Guid homeKey, int userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Read(homeKey) is not { } record)
        {
            return new ShowcaseRemovalResult(true, 0);
        }

        try
        {
            using ICoreScope scope = _scopes.CreateCoreScope();
            int removed = 0;

            // Recorded nodes only, and the root first: deleting a parent takes its children with it, so count
            // every recorded page that is gone afterwards rather than the delete calls that ran.
            foreach (Guid key in record.Pages)
            {
                if (ContentByKey(key) is { } page)
                {
                    _content.Delete(page, userId);
                }
            }

            removed = record.Pages.Count(k => ContentByKey(k) is null);

            foreach (Guid key in record.Media)
            {
                if (MediaByKey(key) is { } media)
                {
                    _media.Delete(media, userId);
                }
            }

            _keyValues.SetValue(RecordKey(homeKey), string.Empty);
            scope.Complete();
            await _urls.DeleteUrlsFromCacheAsync(record.Pages).ConfigureAwait(false);
            return new ShowcaseRemovalResult(true, removed);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "The Component Showcase could not be removed for {Home}.", homeKey);
            return new ShowcaseRemovalResult(false, 0, "The showcase could not be removed: " + ex.Message);
        }
    }

    // ---------------------------------------------------------------- pages

    private void CreatePage(
        BlueprintPage page,
        int parentId,
        int userId,
        ShowcaseRecord record,
        BlueprintReferences refs,
        List<(BlueprintPage, IContent, bool)> touched)
    {
        IContent? content = Existing(page, parentId, record);
        bool isNew = content is null;
        if (content is null)
        {
            content = _content.Create(page.Name, parentId, SiteBuilderAliases.PageDocumentType, userId);
            _content.Save(content, userId);
        }

        refs.Pages[page.Ref] = content.Key;
        refs.PageNames[page.Ref] = content.Name ?? page.Name;
        touched.Add((page, content, isNew));
        foreach (BlueprintPage child in page.Children)
        {
            CreatePage(child, content.Id, userId, record, refs, touched);
        }
    }

    /// <summary>A page this installer created before, found by name among the parent's children and confirmed
    /// against the record: a page with the same name that the installer did not create is never touched.</summary>
    private IContent? Existing(BlueprintPage page, int parentId, ShowcaseRecord record)
    {
        foreach (IContent child in _content.GetPagedChildren(parentId, 0, 200, out _))
        {
            if (record.Pages.Contains(child.Key) && string.Equals(child.Name, page.Name, StringComparison.Ordinal))
            {
                return child;
            }
        }

        return null;
    }

    private static void ApplyValues(BlueprintPage page, IContent content, IBlueprintSchema schema, BlueprintValueConverter converter, BlueprintReferences refs)
    {
        if (schema.Get(content.ContentType.Alias) is not { } type)
        {
            refs.Warnings.Add($"Document type '{content.ContentType.Alias}' is missing.");
            return;
        }

        foreach ((string alias, JsonNode? value) in page.Values)
        {
            if (type.Properties.TryGetValue(alias, out BlueprintProperty? property))
            {
                content.SetValue(alias, converter.DocumentValue(property, value));
            }
            else
            {
                refs.Warnings.Add($"'{type.Alias}' has no property '{alias}' (value skipped).");
            }
        }

        if (page.Blocks.Count > 0 && type.Properties.TryGetValue(SiteBuilderAliases.BlocksProperty, out BlueprintProperty? blocks))
        {
            content.SetValue(SiteBuilderAliases.BlocksProperty, converter.BuildGrid(blocks, page.Blocks).ToJsonString());
        }
    }

    // ------------------------------------------------------------- by key

    // IContentService.GetById(Guid) moved to a base interface in Umbraco 18: map the key to the id (same on 17 and 18).
    private IContent? ContentByKey(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }

    private IMedia? MediaByKey(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Media);
        return id.Success ? _media.GetById(id.Result) : null;
    }

    // ---------------------------------------------------------------- site

    private static string MediaFolderName(IContent home) => (home.Name ?? "Website") + " showcase";

    /// <summary>The site's own theme colours the demonstration images, exactly as a starter site's do.</summary>
    private IReadOnlyDictionary<string, string> ThemeVariables(IContent home)
    {
        ThemeDefinition? theme = _themes.All.FirstOrDefault();
        return theme is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : SvgTemplates.ThemeVariables(theme, home.Name ?? "This website");
    }

    // ---------------------------------------------------------------- record

    private sealed record ShowcaseRecord(string Version, Guid? MediaFolder, IReadOnlyList<Guid> Pages, IReadOnlyList<Guid> Media);

    private ShowcaseRecord? Read(Guid homeKey)
    {
        string? json = _keyValues.GetValue(RecordKey(homeKey));
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ShowcaseRecord>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Write(Guid homeKey, ShowcaseRecord record) =>
        _keyValues.SetValue(RecordKey(homeKey), JsonSerializer.Serialize(record));
}
