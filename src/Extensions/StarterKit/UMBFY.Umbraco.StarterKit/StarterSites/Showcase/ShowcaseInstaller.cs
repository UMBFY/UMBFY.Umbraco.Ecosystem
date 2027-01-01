using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Strings;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.StarterSites.Showcase;

/// <summary>
/// Whether a site has the showcase, and what is not right about it. <paramref name="MissingPages"/> counts the
/// pages the generator plans that this site has not got, or has got but never published — the number the
/// dashboard offers to install. <paramref name="OutdatedPages"/> counts pages an earlier generator made: their
/// content is the customer's now, so a newer generator never rewrites them, and the only way to regenerate one
/// is to remove the showcase and install it again.
/// <paramref name="RootKey"/> is the showcase's own index page: what a delete guard (Content Guard's Safe Delete) is
/// asked about before the showcase is removed.
/// </summary>
public sealed record ShowcaseStatus(
    bool Installed, int Pages, int MissingPages, string? Version, int OutdatedPages = 0, Guid? RootKey = null);

public sealed record ShowcaseInstallResult(
    bool Success,
    Guid? RootKey,
    int PagesCreated,
    int MediaCreated,
    IReadOnlyList<string> Warnings,
    string? Error = null,
    int PagesPublished = 0,
    int PagesIncomplete = 0)
{
    public static ShowcaseInstallResult Failed(string error) => new(false, null, 0, 0, [], error);
}

/// <summary>
/// What a removal did. <paramref name="PagesKept"/> counts demonstration pages left in place because the
/// customer put their own pages underneath them: deleting one would take their work with it.
/// </summary>
public sealed record ShowcaseRemovalResult(
    bool Success,
    int PagesRemoved,
    string? Error = null,
    int PagesKept = 0,
    int MediaKept = 0,
    IReadOnlyList<string>? Warnings = null);

/// <summary>Installs, refreshes and removes the Component Showcase for one website.</summary>
public interface IShowcaseInstaller
{
    ShowcaseStatus Status(Guid homeKey);

    /// <summary>
    /// The content this site's showcase owns. Callers that copy or move a website read it so the demonstration
    /// pages are left behind: a copy of them would belong to no site's record, so nothing could ever remove it.
    /// </summary>
    IReadOnlyCollection<Guid> OwnedPages(Guid homeKey);

    Task<ShowcaseInstallResult> InstallAsync(Guid homeKey, int userId, CancellationToken cancellationToken = default);

    Task<ShowcaseRemovalResult> RemoveAsync(Guid homeKey, int userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Writes the plan <see cref="ShowcaseBlueprintBuilder"/> produced into one site, and nothing else. Two rules carry
/// the whole design: the installer records every node it creates against the site, and it never writes to a node it
/// did not create. So installing twice adds only what is missing, a customer's edits to a demonstration page are
/// safe from the next install, and removal deletes exactly the recorded nodes and leaves the website untouched.
/// </summary>
public sealed partial class ShowcaseInstaller : IShowcaseInstaller
{
    private const string FolderMediaType = "Folder";

    /// <summary>Bumped when the generator's output changes shape; recorded so a site can say it is behind.</summary>
    internal const string GeneratorVersion = "showcase-v5";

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
    private readonly IRelationService _relations;
    private readonly IDocumentUrlService _urls;
    private readonly ICoreScopeProvider _scopes;
    private readonly ILogger<ShowcaseInstaller> _logger;
    private readonly TimeProvider _time;
    private readonly ILanguageService? _languages;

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
        IRelationService relations,
        IDocumentUrlService urls,
        ICoreScopeProvider scopes,
        ILogger<ShowcaseInstaller> logger,
        TimeProvider? time = null,
        ILanguageService? languages = null)
    {
        _languages = languages;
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
        _relations = relations;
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

        // Identity, not arithmetic: a plan ref either has a live, published page on this site or it is missing.
        // Counting pages instead would call a site complete after the generator gained a variant of a component
        // it already has — that adds a block to a page, so the count never moves.
        Dictionary<string, ShowcasePageRecord> owned = Owned(record);
        int live = 0;
        int missing = 0;
        foreach (BlueprintPage page in _builder.Build().Pages.SelectMany(p => p.SelfAndDescendants()))
        {
            if (owned.TryGetValue(page.Ref, out ShowcasePageRecord? entry) && ContentByKey(entry.Key) is { } node)
            {
                live++;
                if (!entry.Published || !PublishedContentCompat.IsPublished(node))
                {
                    missing++;
                }
            }
            else
            {
                missing++;
            }
        }

        // A record written before refs were kept cannot be matched this way: its pages are counted as they are,
        // and the site is reported complete, so an upgrade never deletes or duplicates what it cannot identify.
        if (owned.Count == 0 && record.Pages.Count > 0)
        {
            live = record.Pages.Count(p => ContentByKey(p.Key) is not null);
            missing = 0;
        }

        int outdated = record.Pages.Count(p =>
            !string.Equals(p.Version, GeneratorVersion, StringComparison.Ordinal) && ContentByKey(p.Key) is not null);

        Guid? root = owned.TryGetValue(ShowcaseBlueprintBuilder.IndexRef, out ShowcasePageRecord? indexEntry) && ContentByKey(indexEntry.Key) is not null
            ? indexEntry.Key
            : null;
        return new ShowcaseStatus(live > 0, live, missing, record.Version, outdated, root);
    }

    /// <summary>The recorded pages that still carry a plan ref, by ref: this site's showcase, as it stands.</summary>
    private static Dictionary<string, ShowcasePageRecord> Owned(ShowcaseRecord record)
    {
        Dictionary<string, ShowcasePageRecord> owned = new(StringComparer.Ordinal);
        foreach (ShowcasePageRecord page in record.Pages)
        {
            if (!string.IsNullOrEmpty(page.Ref))
            {
                owned[page.Ref] = page;
            }
        }

        return owned;
    }

    public IReadOnlyCollection<Guid> OwnedPages(Guid homeKey) =>
        Read(homeKey) is { } record ? [.. record.Pages.Select(p => p.Key)] : [];

    public async Task<ShowcaseInstallResult> InstallAsync(Guid homeKey, int userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // ADR-0023: when the pages vary by culture, the showcase is written in the default language.
        string? culture = _languages is null ? null : await _languages.GetDefaultIsoCodeAsync().ConfigureAwait(false);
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

        // A record written before refs were kept is complete but cannot be identified page by page. Installing
        // over it creates nothing and writes the refs in, so the next upgrade and the next removal both know
        // which page is which; after that this site takes the quick answer like any other.
        bool identified = record.Pages.Count == 0 || Owned(record).Count > 0;
        if (status.Installed && status.MissingPages == 0 && identified)
        {
            // #268: every page is published, so nothing is written — but a published page is only reachable once
            // the router's segment rows exist, and an install that was cut short (a locked database at scope exit,
            // a crash between publishing and the refresh below) leaves them published and unrouted. Status cannot
            // see that, so nothing would ever repair it. Refreshing the branch here is idempotent and makes
            // "Install again" the repair: the only cost is one branch walk, and only when an operator asks.
            Guid? installedRoot = record.Pages.Count > 0 ? record.Pages[0].Key : null;
            List<IContent> rows = [];
            foreach (ShowcasePageRecord entry in record.Pages)
            {
                // By key from the database, not by walking descendants: an install cut short leaves the pages
                // published in the database while the published cache never heard of them, and a branch walk
                // reads that cache, so it would find nothing to register.
                if (ContentByKey(entry.Key) is { } node && PublishedContentCompat.IsPublished(node))
                {
                    rows.Add(node);
                }
            }

            if (rows.Count > 0)
            {
                try
                {
                    await _urls.CreateOrUpdateUrlSegmentsAsync(rows).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _logger.LogWarning(ex, "The Component Showcase URLs could not be refreshed for {Home}.", homeKey);
                    return new ShowcaseInstallResult(
                        true,
                        installedRoot,
                        0,
                        0,
                        ["The pages are installed, but their addresses will only work after the next restart."]);
                }
            }

            return new ShowcaseInstallResult(true, installedRoot, 0, 0, []);
        }

        ShowcasePlan plan = _builder.Build();
        UmbracoBlueprintSchema schema = await UmbracoBlueprintSchema.LoadAsync(_contentTypes, _dataTypes).ConfigureAwait(false);
        BlueprintReferences refs = new(home.Name ?? "This website", _time.GetLocalNow().DateTime);
        BlueprintValueConverter converter = new(schema, refs);

        List<ShowcasePageRecord> pages = [.. record.Pages];
        Dictionary<Guid, int> index = [];
        for (int i = 0; i < pages.Count; i++)
        {
            index[pages[i].Key] = i;
        }

        Dictionary<string, ShowcasePageRecord> owned = Owned(record);
        List<Guid> mediaKeys = [.. record.Media];
        int pagesCreated = 0;
        int mediaCreated = 0;
        int pagesPublished = 0;
        int pagesIncomplete = 0;

        Guid? branchRoot = null;
        ShowcaseInstallResult result;
        IMedia? folder = null;

        // RELEASE-GATES §26: no outer scope. Each save and publish commits on its own, so the relations update Umbraco
        // runs after every commit covers one item and takes milliseconds. Wrapped in one scope, that update covered
        // the whole showcase and took seconds; on SQLite any other commit landing inside it (Umbraco's own server
        // heartbeat, a package's background job) makes its write fail on every retry, and creating a website hung
        // for minutes. The record is written as each item lands instead, so an install that stops part-way is
        // finished, not duplicated, by installing again.
        void Persist() => Write(homeKey, new ShowcaseRecord(GeneratorVersion, folder?.Key, pages, mediaKeys.Distinct().ToArray()));

        try
        {
            // Media first: a page's blocks refer to it. Existing items are reused by name, so a second install
            // does not fill the library with copies.
            folder = record.MediaFolder is { } key ? MediaByKey(key) : null;
            if (plan.Media.Count > 0 && folder is null)
            {
                folder = _media.CreateMedia(MediaFolderName(home), Constants.System.Root, FolderMediaType, userId);
                _media.Save(folder, userId);
                mediaKeys.Add(folder.Key);
                Persist();
            }

            IReadOnlyDictionary<string, string> themeVars = ThemeVariables(home);
            foreach (BlueprintMedia item in plan.Media)
            {
                IMedia? existing = folder is null ? null : AllPages<IMedia>((page, size) => (_media.GetPagedChildren(folder.Id, page, size, out long total), total))
                    .FirstOrDefault(m => string.Equals(m.Name, item.Name, StringComparison.Ordinal));
                if (existing is not null)
                {
                    refs.Media[item.Ref] = existing.Key;
                    continue;
                }

                byte[]? bytes = StarterMediaFiles.IsPhoto(item.Template)
                    ? _catalog.Photo(item.Template)
                    : _catalog.Template(item.Template) is { } template
                        ? Encoding.UTF8.GetBytes(SvgTemplates.Render(template, themeVars, item.Variables))
                        : null;
                if (bytes is null)
                {
                    refs.Warnings.Add($"Demonstration image '{item.Ref}' was skipped: template '{item.Template}' is missing.");
                    continue;
                }

                IMedia created = _media.CreateMedia(item.Name, folder!, StarterMediaFiles.MediaType(item.Template), userId);
                using MemoryStream stream = new(bytes);
                created.SetValue(_mediaFiles, _mediaUrlGenerators, _shortStrings, _contentTypeProvider,
                    Constants.Conventions.Media.File, StarterMediaFiles.FileName(item.Ref, item.Template), stream);
                _media.Save(created, userId);
                refs.Media[item.Ref] = created.Key;
                mediaKeys.Add(created.Key);
                mediaCreated++;
                Persist();
            }

            // Pages: parents before children, and a page that already exists is left exactly as the customer
            // left it — only its key is remembered, so its children can still be added beneath it.
            List<(BlueprintPage Page, IContent Content, bool IsNew)> touched = [];
            foreach (BlueprintPage page in plan.Pages)
            {
                CreatePage(page, home.Id, culture, userId, owned, record, refs, touched, (created, from) =>
                {
                    // Recorded as soon as it exists, unpublished: installing again recognises it by its ref.
                    Remember(pages, index, new ShowcasePageRecord(from.Ref, created.Key, GeneratorVersion, false));
                    Persist();
                });
            }

            foreach ((BlueprintPage page, IContent content, bool isNew) in touched)
            {
                if (isNew)
                {
                    ApplyValues(page, content, schema, converter, refs, culture);
                    _content.Save(content, userId);
                    pagesCreated++;
                }

                // The ref is written whether the page is new or was found: a record that predates refs gains
                // them here, so the next install and the next removal both know this page by what it is for.
                Remember(pages, index, new ShowcasePageRecord(
                    page.Ref,
                    content.Key,
                    isNew ? GeneratorVersion : VersionOf(pages, index, content.Key),
                    PublishedContentCompat.IsPublished(content)));
            }

            // Publishing: a page created now, and one an earlier install created but could not publish. Until a
            // page is published it is not installed, so it is tried again rather than counted as done.
            List<IContent> published = [];
            foreach ((BlueprintPage page, IContent content, bool isNew) in touched)
            {
                if (!isNew && PublishedContentCompat.IsPublished(content))
                {
                    continue;
                }

                bool ok = _content.Publish(content, ["*"], userId).Success;
                if (ok)
                {
                    published.Add(content);
                    pagesPublished++;
                }
                else
                {
                    pagesIncomplete++;
                    refs.Warnings.Add($"'{page.Name}' was created but could not be published. Installing again will try it again.");
                }

                Remember(pages, index, new ShowcasePageRecord(page.Ref, content.Key, VersionOf(pages, index, content.Key), ok));
                Persist();
            }

            // Publishing through IContentService does not write the routing table that IDocumentUrlService owns,
            // so a page published this way answers 404 until the next full rebuild. Register the segments here.
            if (published.Count > 0)
            {
                await _urls.CreateOrUpdateUrlSegmentsAsync(published).ConfigureAwait(false);
                branchRoot = published[0].Key;
            }

            Persist();
            result = new ShowcaseInstallResult(
                pagesIncomplete == 0,
                touched.Count > 0 ? touched[0].Content.Key : null,
                pagesCreated,
                mediaCreated,
                refs.Warnings,
                pagesIncomplete == 0
                    ? null
                    : $"{pagesIncomplete} of {pagesPublished + pagesIncomplete} pages could not be published. The rest are installed; install again to try the others.",
                pagesPublished,
                pagesIncomplete);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "The Component Showcase could not be installed for {Home}.", homeKey);

            // Pages are created and published through the content service, which commits as it goes, so a
            // failure late in the install — the site database locked while the scope closed, say — leaves what
            // it had already written on the website. Saying only "could not be installed" sent the person
            // looking for a clean site that is not there. Report what is actually on it, from the record the
            // install keeps, so they can finish the install (it is idempotent) or remove what it left.
            ShowcaseStatus left = Status(homeKey);
            string[] standing = left.Pages > 0
                ?
                [
                    left.Pages == 1
                        ? "One demonstration page was written to the website before this failed. Run the install again to finish it, or remove the showcase to clear it."
                        : $"{left.Pages} demonstration pages were written to the website before this failed. Run the install again to finish it, or remove the showcase to clear them.",
                ]
                : [];

            return new ShowcaseInstallResult(
                false,
                null,
                0,
                0,
                standing,
                "The showcase could not be installed: " + Explain(ex));
        }

        // Writing the rows is only half of it: the router answers from a cache of them, which stays stale
        // until something refreshes it, so a freshly published branch answers 404 until the next restart.
        // This runs outside any write scope: asked for inside one, the branch walk waits on the write lock that
        // scope holds and the install never finishes.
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

    /// <summary>Why an operation was cancelled, in the words of whoever cancelled it.</summary>
    internal static string Reasons(OperationResult result) =>
        string.Join(" ", (result.EventMessages?.GetAll() ?? []).Select(m => m.Message).Where(m => !string.IsNullOrWhiteSpace(m)).Distinct());

    public async Task<ShowcaseRemovalResult> RemoveAsync(Guid homeKey, int userId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (Read(homeKey) is not { } record)
        {
            return new ShowcaseRemovalResult(true, 0);
        }

        try
        {
            // RELEASE-GATES §26: no outer scope, as for the install. Each delete commits on its own, so the work
            // Umbraco does after each commit covers one subtree; wrapped in one scope it covered the whole showcase
            // and, on SQLite, hung the removal whenever another commit landed in the middle. A removal that stops
            // part-way leaves the record naming pages that are gone; those read as missing, and removing again
            // finishes the job.
            List<string> warnings = [];
            List<ShowcasePageRecord> survivors = [];
            List<Guid> survivingMedia = [];
            List<Guid> gone = [];
            int removed = 0;

            // Recorded nodes only, and only the ones that are still there.
            Dictionary<Guid, IContent> nodes = [];
            foreach (ShowcasePageRecord page in record.Pages)
            {
                if (ContentByKey(page.Key) is { } node)
                {
                    nodes[page.Key] = node;
                }
            }

            // A demonstration page the customer has built under is not ours to delete: Umbraco deletes a page's
            // descendants with it, so that would take their work too. Keep such a page, and with it every
            // recorded page above it, because deleting one of those would delete the kept page just the same.
            HashSet<Guid> recorded = [.. nodes.Keys];
            HashSet<Guid> keep = [.. nodes.Where(n => HasUnrecordedDescendant(n.Value, recorded)).Select(n => n.Key)];

            // A page the customer has moved out of the showcase is theirs now: they kept it on purpose, in their
            // own part of the tree, so removing the showcase must not take it with them. Only the index page and
            // what still sits under it is removed. With no index page left there is nothing to measure against,
            // so the recorded pages are treated as they were before.
            if (nodes.Values.FirstOrDefault(n => RefOf(record, n.Key) == ShowcaseBlueprintBuilder.IndexRef) is { } indexPage)
            {
                foreach (IContent node in nodes.Values)
                {
                    if (node.Key != indexPage.Key && !AncestorIds(node).Contains(indexPage.Id))
                    {
                        keep.Add(node.Key);
                    }
                }
            }

            // Umbraco deletes a page's descendants with it, and every delete raises its notifications and its
            // cache work. So the tops of the removable subtrees are deleted, not all forty-odd pages one by
            // one: the same pages go, in seconds rather than minutes. Nothing is assumed from that — every
            // recorded page is looked for afterwards, and one that is still there is reported, not counted.
            IContent[] doomed = [.. nodes.Values.Where(n => !keep.Contains(n.Key))];
            HashSet<int> doomedIds = [.. doomed.Select(n => n.Id)];
            HashSet<int> refused = [];
            foreach (IContent node in doomed.Where(n => !AncestorIds(n).Any(doomedIds.Contains)))
            {
                // Another package may refuse a delete (Content Guard's Safe Delete): pass its reason on. Without it the
                // pages were reported as the customer's own, which they are not.
                OperationResult deleted = _content.Delete(node, userId);
                if (!deleted.Success)
                {
                    refused.Add(node.Id);
                    warnings.Add($"\"{node.Name}\" could not be deleted. {Reasons(deleted)}".TrimEnd());
                }
            }

            foreach (ShowcasePageRecord page in record.Pages)
            {
                if (ContentByKey(page.Key) is null)
                {
                    removed++;
                    gone.Add(page.Key);
                }
                else
                {
                    survivors.Add(page);
                }
            }

            bool Refused(ShowcasePageRecord page) =>
                nodes.TryGetValue(page.Key, out IContent? node) && (refused.Contains(node.Id) || AncestorIds(node).Any(refused.Contains));
            int keptPages = survivors.Count(p => !Refused(p));
            if (keptPages > 0)
            {
                warnings.Add(keptPages == 1
                    ? "One demonstration page was kept because it is now yours: your own pages sit underneath it, or you moved it out of the showcase. Delete it yourself if you do not want it."
                    : $"{keptPages} demonstration pages were kept because they are now yours: your own pages sit underneath them, or you moved them out of the showcase. Delete them yourself if you do not want them.");
            }

            // Images: one an editor reused on a page outside the showcase stays, and so does the folder for as
            // long as anything is still in it.
            HashSet<Guid> removedPages = [.. gone];
            int keptMedia = 0;
            int refusedMedia = 0;
            foreach (Guid key in record.Media)
            {
                if (key == record.MediaFolder || MediaByKey(key) is not { } media)
                {
                    continue;
                }

                if (ReferencedElsewhere(media, removedPages))
                {
                    survivingMedia.Add(key);
                    keptMedia++;
                }
                else if (_media.Delete(media, userId) is { Success: false })
                {
                    survivingMedia.Add(key);
                    refusedMedia++;
                }
            }

            if (record.MediaFolder is { } folderKey && MediaByKey(folderKey) is { } folder)
            {
                _media.GetPagedChildren(folder.Id, 0, 1, out long inFolder);
                if (inFolder > 0 || _media.Delete(folder, userId) is { Success: false })
                {
                    survivingMedia.Add(folderKey);
                }
            }

            if (keptMedia > 0)
            {
                warnings.Add(keptMedia == 1
                    ? "One demonstration image is still used outside the showcase and was kept."
                    : $"{keptMedia} demonstration images are still used outside the showcase and were kept.");
            }

            if (refusedMedia > 0)
            {
                warnings.Add(refusedMedia == 1
                    ? "One demonstration image could not be deleted. Remove the showcase again to retry it."
                    : $"{refusedMedia} demonstration images could not be deleted. Remove the showcase again to retry them.");
            }

            // Whatever survived is still the showcase's: the record keeps it, so a later install recognises it
            // instead of building a second copy, and a later removal can finish once the customer's pages move.
            if (survivors.Count > 0 || survivingMedia.Count > 0)
            {
                Write(homeKey, record with { Pages = survivors, Media = [.. survivingMedia.Distinct()] });
            }
            else
            {
                _keyValues.SetValue(RecordKey(homeKey), string.Empty);
            }

            await _urls.DeleteUrlsFromCacheAsync(gone).ConfigureAwait(false);
            return refused.Count > 0 && removed == 0
                ? new ShowcaseRemovalResult(false, 0, string.Join(" ", warnings.Take(refused.Count)), keptPages, keptMedia, warnings)
                : new ShowcaseRemovalResult(true, removed, null, keptPages, keptMedia, warnings);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "The Component Showcase could not be removed for {Home}.", homeKey);
            return new ShowcaseRemovalResult(false, 0, "The showcase could not be removed: " + Explain(ex));
        }
    }

    // ---------------------------------------------------------------- pages

    private void CreatePage(
        BlueprintPage page,
        int parentId,
        string? culture,
        int userId,
        Dictionary<string, ShowcasePageRecord> owned,
        ShowcaseRecord record,
        BlueprintReferences refs,
        List<(BlueprintPage, IContent, bool)> touched,
        Action<IContent, BlueprintPage> created)
    {
        IContent? content = Existing(page, parentId, owned, record);
        bool isNew = content is null;
        if (content is null)
        {
            content = _content.Create(page.Name, parentId, SiteBuilderAliases.PageDocumentType, userId);
            CultureContent.SetName(content, page.Name, culture);
            _content.Save(content, userId);
            created(content, page);
        }

        refs.Pages[page.Ref] = content.Key;
        refs.PageNames[page.Ref] = content.Name ?? page.Name;
        touched.Add((page, content, isNew));
        foreach (BlueprintPage child in page.Children)
        {
            CreatePage(child, content.Id, culture, userId, owned, record, refs, touched, created);
        }
    }

    /// <summary>
    /// The page this installer made from <paramref name="page"/>, if it is still there. The plan ref in the
    /// record is the identity, never the name: a demonstration page the customer renamed is recognised rather
    /// than built a second time, and a page of their own that happens to share a name is never touched. A record
    /// written before refs were kept has none, so its pages are still matched by name among the parent's
    /// children, and only when the record owns them.
    /// </summary>
    private IContent? Existing(BlueprintPage page, int parentId, Dictionary<string, ShowcasePageRecord> owned, ShowcaseRecord record)
    {
        if (owned.TryGetValue(page.Ref, out ShowcasePageRecord? entry))
        {
            // Wherever the customer has moved it to: it is ours, so it is never duplicated here.
            return ContentByKey(entry.Key);
        }

        HashSet<Guid> legacy = [.. record.Pages.Where(p => p.Ref.Length == 0).Select(p => p.Key)];
        if (legacy.Count == 0)
        {
            return null;
        }

        foreach (IContent child in AllPages<IContent>((page, size) => (_content.GetPagedChildren(parentId, page, size, out long total), total)))
        {
            if (legacy.Contains(child.Key) && string.Equals(child.Name, page.Name, StringComparison.Ordinal))
            {
                return child;
            }
        }

        return null;
    }

    /// <summary>The ids on a node's path, itself excluded: Umbraco stores them on the node.</summary>
    /// <summary>
    /// What to tell the person. A locked site database is the one failure here that is not a defect and that
    /// they can do something about: SQLite allows one writer, so a long write — forty-odd pages created and
    /// published in one transaction — fails at the end if another connection is busy with the database.
    /// Umbraco waits out its SQLite timeout first, so the call can take about ten minutes to come back. The
    /// work is rolled back whole, nothing is half-installed, and the same operation on SQL Server, which
    /// production uses, is not affected.
    /// </summary>
    internal static string Explain(Exception ex)
    {
        for (Exception? current = ex; current is not null; current = current.InnerException)
        {
            if (current is AggregateException aggregate)
            {
                foreach (Exception inner in aggregate.InnerExceptions)
                {
                    string explained = Explain(inner);
                    if (!string.Equals(explained, inner.Message, StringComparison.Ordinal))
                    {
                        return explained;
                    }
                }
            }

            if (current.Message.Contains("database is locked", StringComparison.OrdinalIgnoreCase))
            {
                return "the site database was locked by something else writing to it, so nothing was changed. "
                     + "SQLite allows one writer at a time: close the backoffice's other tabs and try again, or "
                     + "move the website to SQL Server, which production uses.";
            }
        }

        return ex.Message;
    }

    /// <summary>What the record says this page was created for, or an empty string.</summary>
    private static string RefOf(ShowcaseRecord record, Guid key) =>
        record.Pages.FirstOrDefault(p => p.Key == key)?.Ref ?? string.Empty;

    private static IEnumerable<int> AncestorIds(IContent node) =>
        node.Path.Split(',').Select(p => int.TryParse(p, out int id) ? id : -1).Where(id => id > 0 && id != node.Id);

    /// <summary>Whether anything the record does not own sits under this page, at any depth.</summary>
    private bool HasUnrecordedDescendant(IContent node, HashSet<Guid> recorded)
    {
        // Every child, not the first page: a customer page past the first page would otherwise go unseen and be
        // deleted with its parent.
        foreach (IContent child in AllPages<IContent>((page, size) => (_content.GetPagedChildren(node.Id, page, size, out long total), total)))
        {
            if (!recorded.Contains(child.Key) || HasUnrecordedDescendant(child, recorded))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether anything outside the pages just deleted still points at this image. Umbraco records a relation
    /// for every document that uses a media item, so a demonstration image an editor reused on a page of their
    /// own is recognised and kept. Both ends of the relation are read: keeping an image that turns out to be
    /// unused costs a file, deleting one that is used breaks a page.
    /// </summary>
    private bool ReferencedElsewhere(IMedia media, HashSet<Guid> removedPages)
    {
        // Every relation, not the first page: an image used by more pages than one page holds would otherwise be
        // judged by the removed pages alone.
        IEnumerable<IUmbracoEntity> related =
            AllPages<IUmbracoEntity>((page, size) => (_relations.GetPagedParentEntitiesByChildId(media.Id, page, size, out long total, UmbracoObjectTypes.Document), total))
            .Concat(AllPages<IUmbracoEntity>((page, size) => (_relations.GetPagedChildEntitiesByParentId(media.Id, page, size, out long total, UmbracoObjectTypes.Document), total)));
        return related.Any(e => !removedPages.Contains(e.Key));
    }

    /// <summary>
    /// Reads a paged Umbraco query to the end, a page at a time (lazily, so a caller that stops early reads no
    /// further). Stops on an empty page too, so a total that changes underneath cannot loop forever.
    /// </summary>
    internal static IEnumerable<T> AllPages<T>(Func<long, int, (IEnumerable<T> Items, long Total)> read, int pageSize = 500)
    {
        for (long page = 0; ; page++)
        {
            (IEnumerable<T> items, long total) = read(page, pageSize);
            int count = 0;
            foreach (T item in items)
            {
                count++;
                yield return item;
            }

            if (count == 0 || (page + 1) * pageSize >= total)
            {
                yield break;
            }
        }
    }

    /// <summary>Keeps one entry per node, so installing twice never records the same page twice.</summary>
    private static void Remember(List<ShowcasePageRecord> pages, Dictionary<Guid, int> index, ShowcasePageRecord entry)
    {
        if (index.TryGetValue(entry.Key, out int at))
        {
            pages[at] = entry;
            return;
        }

        index[entry.Key] = pages.Count;
        pages.Add(entry);
    }

    /// <summary>The generator that made a page: kept as it is, because its content is the customer's now.</summary>
    private static string VersionOf(List<ShowcasePageRecord> pages, Dictionary<Guid, int> index, Guid key) =>
        index.TryGetValue(key, out int at) ? pages[at].Version : GeneratorVersion;

    private static void ApplyValues(BlueprintPage page, IContent content, IBlueprintSchema schema, BlueprintValueConverter converter, BlueprintReferences refs, string? culture)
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
                CultureContent.SetValue(content, alias, converter.DocumentValue(property, value), culture);
            }
            else
            {
                refs.Warnings.Add($"'{type.Alias}' has no property '{alias}' (value skipped).");
            }
        }

        if (page.Blocks.Count > 0 && type.Properties.TryGetValue(SiteBuilderAliases.BlocksProperty, out BlueprintProperty? blocks))
        {
            CultureContent.SetValue(content, SiteBuilderAliases.BlocksProperty, converter.BuildGrid(blocks, page.Blocks).ToJsonString(), culture);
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

    /// <summary>
    /// The colours of the theme this website actually uses, so the demonstration images match the site rather
    /// than whichever built-in theme happens to sort first. A website on a theme an editor built is read from
    /// that theme's own node, exactly as the design editors and the render path read it; a website on a preset
    /// is resolved by id; a website on neither falls back to the default theme.
    /// </summary>
    private IReadOnlyDictionary<string, string> ThemeVariables(IContent home)
    {
        string siteName = home.Name ?? "This website";
        try
        {
            IContent? settings = Picked(home, SiteBuilderAliases.SiteSettings);
            IContent? themeNode = (settings is null ? null : Picked(settings, SiteBuilderAliases.SiteTheme))
                ?? Picked(home, SiteBuilderAliases.SiteTheme);
            if (themeNode is not null)
            {
                ThemeRecipe recipe = ThemeRecipe.Parse(themeNode.GetValue<string>(SiteBuilderAliases.ThemeDesign)) ?? new ThemeRecipe();
                ThemeBuildResult built = ThemeRecipeBuilder.Build(
                    recipe, ThemeRecipeBuilder.ThemeIdFor(themeNode.Key), themeNode.Name ?? siteName);
                return SvgTemplates.ThemeVariables(built.Effective.Tokens.Colors, siteName);
            }

            EffectiveTheme effective = _themes.Resolve(SelectedThemeId(settings) ?? SelectedThemeId(home));
            return SvgTemplates.ThemeVariables(effective.Tokens.Colors, siteName);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException and not OperationCanceledException)
        {
            // Demonstration images are worth less than the install: fall back to the default theme's colours.
            _logger.LogWarning(ex, "The theme of {Home} could not be read; the showcase images use the default theme.", home.Key);
            return SvgTemplates.ThemeVariables(_themes.Resolve(null).Tokens.Colors, siteName);
        }
    }

    /// <summary>The theme id chosen with the Theme selector (preset mode), as the website resolves it.</summary>
    private static string? SelectedThemeId(IContent? content)
    {
        if (content is null || !content.HasProperty(SiteBuilderAliases.Theme) ||
            content.GetValue<string>(SiteBuilderAliases.Theme) is not { Length: > 0 } json)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<ThemeSelectorValue>(json, PropertyEditorJson.Options) is
                { Mode: StyleValueMode.Preset, ThemeId: { Length: > 0 } id }
                ? id
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The node a picker property points at, read from the key in its stored UDI.</summary>
    private IContent? Picked(IContent content, string alias)
    {
        if (!content.HasProperty(alias) || content.GetValue(alias)?.ToString() is not { } value ||
            KeyPattern().Match(value) is not { Success: true } match ||
            !Guid.TryParse(match.Value, out Guid key))
        {
            return null;
        }

        return ContentByKey(key) is { Trashed: false } picked ? picked : null;
    }

    [GeneratedRegex("[0-9a-fA-F]{32}|[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}")]
    private static partial Regex KeyPattern();

    // ---------------------------------------------------------------- record

    /// <summary>
    /// One page this installer made: the plan ref it was made from, the node it became, the generator that made
    /// it, and whether it reached a published state. The ref is the identity — a page is recognised by what it
    /// was made from, never by its name, so renaming a demonstration page does not make the installer forget it
    /// or build a second one beside it.
    /// </summary>
    private sealed record ShowcasePageRecord(string Ref, Guid Key, string Version, bool Published);

    private sealed record ShowcaseRecord(
        string Version,
        Guid? MediaFolder,
        IReadOnlyList<ShowcasePageRecord> Pages,
        IReadOnlyList<Guid> Media);

    private ShowcaseRecord? Read(Guid homeKey)
    {
        string? json = _keyValues.GetValue(RecordKey(homeKey));
        if (string.IsNullOrWhiteSpace(json))
        {
            return null;
        }

        try
        {
            JsonNode? node = JsonNode.Parse(json);
            if (node is not JsonObject obj)
            {
                return null;
            }

            string version = obj["Version"]?.GetValue<string>() ?? GeneratorVersion;
            Guid? folder = obj["MediaFolder"]?.GetValue<Guid?>();
            Guid[] media = obj["Media"] is JsonArray mediaArray
                ? [.. mediaArray.Select(m => m!.GetValue<Guid>())]
                : [];

            List<ShowcasePageRecord> pages = [];
            if (obj["Pages"] is JsonArray pageArray)
            {
                foreach (JsonNode? item in pageArray)
                {
                    // A record written before refs were kept holds bare keys. Those pages are still owned, and
                    // still removable; they have no ref, so they are matched by name as they were before.
                    if (item is JsonValue value && value.TryGetValue(out Guid legacy))
                    {
                        pages.Add(new ShowcasePageRecord(string.Empty, legacy, version, true));
                    }
                    else if (item is JsonObject page && page["Key"]?.GetValue<Guid>() is { } key)
                    {
                        pages.Add(new ShowcasePageRecord(
                            page["Ref"]?.GetValue<string>() ?? string.Empty,
                            key,
                            page["Version"]?.GetValue<string>() ?? version,
                            page["Published"]?.GetValue<bool>() ?? true));
                    }
                }
            }

            return new ShowcaseRecord(version, folder, pages, media);
        }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException)
        {
            return null;
        }
    }

    private void Write(Guid homeKey, ShowcaseRecord record) =>
        _keyValues.SetValue(RecordKey(homeKey), JsonSerializer.Serialize(record));
}
