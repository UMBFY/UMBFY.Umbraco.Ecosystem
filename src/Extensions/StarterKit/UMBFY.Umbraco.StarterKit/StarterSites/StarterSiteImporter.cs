using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.IO;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.StarterSites;

public sealed record StarterSiteImportRequest(string KitId, string? ThemeId = null, string? SiteName = null, string? Hostname = null);

public sealed record StarterSiteImportResult(
    bool Success,
    Guid? HomeKey,
    int PagesCreated,
    int MediaCreated,
    IReadOnlyList<string> Warnings,
    string? Error = null,
    Guid? MediaFolderKey = null)
{
    public static StarterSiteImportResult Failed(string error) => new(false, null, 0, 0, [], error);
}

public interface IStarterSiteImporter
{
    Task<StarterSiteImportResult> ImportAsync(StarterSiteImportRequest request, int userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Creates a complete site from a blueprint in one transaction: themed media, the page tree, every
/// block and setting, publishing, and optionally a host name. Each import creates a new, independent
/// site (multi-site friendly); nothing existing is modified.
/// </summary>
public sealed partial class StarterSiteImporter : IStarterSiteImporter
{
    private const string FolderMediaType = "Folder";

    private readonly IStarterSiteCatalog _catalog;
    private readonly IBuiltInThemes _themes;
    private readonly IStarterKitComponentSchemaInstaller _schemaInstaller;
    private readonly IContentTypeService _contentTypes;
    private readonly IDataTypeService _dataTypes;
    private readonly IContentService _content;
    private readonly IMediaService _media;
    private readonly MediaFileManager _mediaFiles;
    private readonly MediaUrlGeneratorCollection _mediaUrlGenerators;
    private readonly IShortStringHelper _shortStrings;
    private readonly IContentTypeBaseServiceProvider _contentTypeProvider;
    private readonly IDomainService _domains;
    private readonly ILanguageService _languages;
    private readonly ICoreScopeProvider _scopes;
    private readonly IDocumentUrlService _urls;
    private readonly IWebsiteSettingsProvisioner _websiteSettings;
    private readonly ILogger<StarterSiteImporter> _logger;
    private readonly TimeProvider _time;

    public StarterSiteImporter(
        IStarterSiteCatalog catalog,
        IBuiltInThemes themes,
        IStarterKitComponentSchemaInstaller schemaInstaller,
        IContentTypeService contentTypes,
        IDataTypeService dataTypes,
        IContentService content,
        IMediaService media,
        MediaFileManager mediaFiles,
        MediaUrlGeneratorCollection mediaUrlGenerators,
        IShortStringHelper shortStrings,
        IContentTypeBaseServiceProvider contentTypeProvider,
        IDomainService domains,
        ILanguageService languages,
        ICoreScopeProvider scopes,
        IDocumentUrlService urls,
        IWebsiteSettingsProvisioner websiteSettings,
        ILogger<StarterSiteImporter> logger,
        TimeProvider? time = null)
    {
        _catalog = catalog;
        _themes = themes;
        _schemaInstaller = schemaInstaller;
        _contentTypes = contentTypes;
        _dataTypes = dataTypes;
        _content = content;
        _media = media;
        _mediaFiles = mediaFiles;
        _mediaUrlGenerators = mediaUrlGenerators;
        _shortStrings = shortStrings;
        _contentTypeProvider = contentTypeProvider;
        _domains = domains;
        _languages = languages;
        _scopes = scopes;
        _urls = urls;
        _websiteSettings = websiteSettings;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    public async Task<StarterSiteImportResult> ImportAsync(StarterSiteImportRequest request, int userId, CancellationToken cancellationToken = default)
    {
        StarterSiteBlueprint? kit = _catalog.Find(request.KitId);
        if (kit is null)
        {
            return StarterSiteImportResult.Failed($"Unknown starter site '{request.KitId}'.");
        }

        // SK-08.10: the kit's header and footer become the website's own Header and Footer nodes.
        kit = KitHeaderFooter.Normalize(kit);

        BlueprintValidationResult validation = BlueprintParser.Validate(kit, _catalog.HasMedia);
        if (!validation.IsValid)
        {
            return StarterSiteImportResult.Failed("The starter site is invalid: " + string.Join(" ", validation.Errors));
        }

        string siteName = (request.SiteName ?? kit.SiteName).Trim();
        if (siteName.Length is 0 or > 100)
        {
            return StarterSiteImportResult.Failed("Please enter a site name (up to 100 characters).");
        }

        string? hostname = NormalizeHost(request.Hostname);
        if (request.Hostname is { Length: > 0 } && hostname is null)
        {
            return StarterSiteImportResult.Failed("The host name is not valid. Use a name like www.example.com or localhost:5000.");
        }

        if (hostname is not null && _domains.Exists(hostname))
        {
            return StarterSiteImportResult.Failed($"The host name '{hostname}' is already assigned to another site.");
        }

        ThemeDefinition? theme = ResolveTheme(request.ThemeId ?? kit.DefaultTheme);
        if (theme is null)
        {
            return StarterSiteImportResult.Failed($"Unknown theme '{request.ThemeId}'.");
        }

        if (_contentTypes.Get(SiteBuilderAliases.HomeDocumentType) is null ||
            _contentTypes.Get(SiteBuilderAliases.ArticleDocumentType) is null ||
            _contentTypes.Get(SiteBuilderAliases.ContactFormBlock) is null ||
            _contentTypes.Get(SiteBuilderAliases.MenuDocumentType) is null ||
            _contentTypes.Get(SiteBuilderAliases.ThemeDocumentType) is null ||
            _contentTypes.Get(SiteBuilderAliases.NavigationFolderDocumentType) is null ||
            _contentTypes.Get(SiteBuilderAliases.SiteSettingsDocumentType) is null ||
            _contentTypes.Get(SiteBuilderAliases.SettingsRootDocumentType) is null ||
            _contentTypes.Get(SiteBuilderAliases.HomeDocumentType)?.PropertyTypeExists(SiteBuilderAliases.SiteSettings) != true)
        {
            ComponentSchemaInstallationResult installed = await _schemaInstaller.EnsureInstalledAsync(cancellationToken).ConfigureAwait(false);
            if (!installed.Success)
            {
                return StarterSiteImportResult.Failed("The Starter Kit schema could not be installed: " + string.Join(" ", installed.Diagnostics));
            }
        }

        UmbracoBlueprintSchema schema = await UmbracoBlueprintSchema.LoadAsync(_contentTypes, _dataTypes).ConfigureAwait(false);
        BlueprintReferences refs = new(siteName, _time.GetLocalNow().DateTime);
        BlueprintValueConverter converter = new(schema, refs);
        IReadOnlyDictionary<string, string> themeVars = SvgTemplates.ThemeVariables(theme, siteName);

        Guid? branchRoot = null;
        StarterSiteImportResult imported;

        // RELEASE-GATES §26: no outer scope. Each save and publish commits on its own, so the relations update Umbraco
        // runs after every commit covers one item and takes milliseconds. Wrapped in one scope, that update covered
        // the whole site and took seconds; on SQLite any other commit landing inside it (Umbraco's own server
        // heartbeat, a package's background job) makes its write fail on every retry, and creating a website hung
        // for minutes. A failure no longer rolls back on its own, so what this import created is removed instead.
        IMedia? createdFolder = null;
        IContent? createdHome = null;
        IContent? createdSettings = null;
        try
        {
            // 1. Media (themed SVG illustrations, logo, avatars) in a folder named after the site.
            IMedia folder = _media.CreateMedia(siteName, Constants.System.Root, FolderMediaType, userId);
            _media.Save(folder, userId);
            createdFolder = folder;
            foreach (BlueprintMedia item in kit.Media)
            {
                byte[] bytes = StarterMediaFiles.IsPhoto(item.Template)
                    ? _catalog.Photo(item.Template)!
                    : Encoding.UTF8.GetBytes(SvgTemplates.Render(_catalog.Template(item.Template)!, themeVars, item.Variables));
                IMedia media = _media.CreateMedia(
                    item.Name.Replace(BlueprintTokens.SiteName, siteName, StringComparison.Ordinal),
                    folder,
                    StarterMediaFiles.MediaType(item.Template),
                    userId);
                using MemoryStream stream = new(bytes);
                media.SetValue(_mediaFiles, _mediaUrlGenerators, _shortStrings, _contentTypeProvider, Constants.Conventions.Media.File, StarterMediaFiles.FileName(item.Ref, item.Template), stream);
                _media.Save(media, userId);
                refs.Media[item.Ref] = media.Key;
            }

            // 2. Page tree (created first so pages can link to each other).
            // ADR-0023: when the pages vary by culture, the kit's text is written in the default language.
            string culture = await _languages.GetDefaultIsoCodeAsync().ConfigureAwait(false);
            List<(BlueprintPage Page, IContent Content)> created = [];
            CreatePage(kit.Home, Constants.System.Root, siteName, culture, userId, refs, created);

            // 3. Website Settings: the new Home got its own settings node when it was saved.
            IContent home = created[0].Content;
            createdHome = home;
            IContent settings = _websiteSettings.LinkedSettings(home) ?? LinkNewSettings(home, siteName, userId);
            createdSettings = settings;
            if (!PublishedContentCompat.IsPublished(settings))
            {
                // Its folders are published before it is filled in and published again (step 5).
                _content.Publish(settings, ["*"], userId);
            }

            SettingsFolders folders = _websiteSettings.EnsureFolders(settings, userId, publish: false);
            settings.SetValue(SiteBuilderAliases.SiteName, siteName);
            settings.SetValue(SiteBuilderAliases.Theme, JsonSerializer.Serialize(
                new JsonObject
                {
                    ["schemaVersion"] = StarterKitSchemaVersions.PropertyEditorValue,
                    ["mode"] = "preset",
                    ["themeId"] = theme.Metadata.Id,
                }));

            // 3a. The site's own Theme node, so the look can be changed in the Theme Designer straight away.
            //     Built-in looks start from the matching preset; other (Theme Engine) themes keep the
            //     built-in selector only.
            IContent? themeNode = null;
            if (ThemeRecipePresets.Find(theme.Metadata.Id) is { } preset)
            {
                themeNode = _content.Create($"{siteName} theme", folders.Designs.Id, SiteBuilderAliases.ThemeDocumentType, userId);
                SeedThemeDesign(themeNode, preset.Recipe.Normalize());
                _content.Save(themeNode, userId);
                settings.SetValue(SiteBuilderAliases.SiteTheme, WebsiteSettingsProvisioner.Udi(themeNode.Key));
            }

            // 3b. The kit's menus, headers and footers, in the site's Navigation folder. Created empty first so
            //     they can refer to each other (a header picks a menu), then filled in.
            List<(BlueprintSettingsNode Node, IContent Content)> settingsNodes = [];
            foreach (BlueprintSettingsNode node in kit.SettingsNodes)
            {
                // New settings already have an empty Website header/footer (SK-08.11): the kit fills those in.
                if (ExistingWebsiteNode(settings, folders.Navigation, node) is { } existing)
                {
                    refs.Settings[node.Ref] = existing.Key;
                    settingsNodes.Add((node, existing));
                    continue;
                }

                IContent child = _content.Create(
                    node.Name.Replace(BlueprintTokens.SiteName, siteName, StringComparison.Ordinal),
                    folders.Navigation.Id,
                    SettingsNodeAlias(node.Type),
                    userId);
                _content.Save(child, userId);
                refs.Settings[node.Ref] = child.Key;
                settingsNodes.Add((node, child));
            }

            foreach ((BlueprintSettingsNode node, IContent child) in settingsNodes)
            {
                ApplySettingsValues(node, child, schema, converter, refs);
                _content.Save(child, userId);
            }

            // 4. Values and blocks (configuration values of the Home blueprint go to its settings).
            foreach ((BlueprintPage page, IContent content) in created)
            {
                ApplyValues(page, content, schema, converter, refs, culture, page.Type == BlueprintPage.HomeType ? settings : null);
                _content.Save(content, userId);
            }

            _content.Save(settings, userId);

            // 5. Publish what is linked before what links to it: Content Guard refuses a page with a link to an
            //    unpublished one. So the pages (parents before children), then the themes and menus, the headers
            //    and footers that use them, and the settings that choose all of these.
            List<IContent> published = [];
            foreach ((BlueprintPage page, IContent content) in created)
            {
                PublishResult result = _content.Publish(content, ["*"], userId);
                if (result.Success)
                {
                    published.Add(content);
                }
                else
                {
                    refs.Warnings.Add($"Page '{page.Name}' was created but not published ({result.Result}).");
                }
            }

            foreach (IContent settingsFolder in new[] { folders.Navigation, folders.Designs })
            {
                if (!_content.Publish(settingsFolder, ["*"], userId).Success)
                {
                    refs.Warnings.Add($"The {settingsFolder.Name} folder was created but not published.");
                }
            }

            if (themeNode is not null && !_content.Publish(themeNode, ["*"], userId).Success)
            {
                refs.Warnings.Add($"'{themeNode.Name}' was created in Global Configuration but not published.");
            }

            foreach ((_, IContent child) in settingsNodes.OrderBy(n => n.Node.Type != BlueprintSettingsNode.MenuType))
            {
                PublishResult result = _content.Publish(child, ["*"], userId);
                if (!result.Success)
                {
                    refs.Warnings.Add($"'{child.Name}' was created in Global Configuration but not published ({result.Result}).");
                }
            }

            PublishResult settingsPublished = _content.Publish(settings, ["*"], userId);
            if (!settingsPublished.Success)
            {
                refs.Warnings.Add($"The site's settings were created but not published ({settingsPublished.Result}).");
            }

            // Publishing through IContentService does not write the routing table that IDocumentUrlService owns, so
            // a page published this way answers 404 until the next full rebuild (the first-boot site only routes
            // because that rebuild runs when the table is still empty). Register the segments here.
            if (published.Count > 0)
            {
                await _urls.CreateOrUpdateUrlSegmentsAsync(published).ConfigureAwait(false);
                branchRoot = published[0].Key;
            }

            // 6. Optional host name.
            Guid homeKey = created[0].Content.Key;
            if (hostname is not null)
            {
                string iso = await _languages.GetDefaultIsoCodeAsync().ConfigureAwait(false);
                Attempt<DomainUpdateResult, DomainOperationStatus> domain = await _domains.UpdateDomainsAsync(
                        homeKey,
                        new DomainsUpdateModel { Domains = [new DomainModel { DomainName = hostname, IsoCode = iso }] })
                    .ConfigureAwait(false);
                if (!domain.Success)
                {
                    refs.Warnings.Add($"The host name could not be assigned ({domain.Status}). Assign it in Content › {siteName} › Culture and Hostnames.");
                }
            }

            _logger.LogInformation(
                "Starter site {Kit} imported as {Site} ({Pages} pages, {Media} media, theme {Theme})",
                kit.Id,
                siteName,
                created.Count,
                kit.Media.Count,
                theme.Metadata.Id);
            imported = new StarterSiteImportResult(true, homeKey, created.Count, kit.Media.Count, refs.Warnings.Distinct().ToArray(), MediaFolderKey: folder.Key);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Starter site {Kit} could not be imported", kit.Id);
            bool cleared = RemovePartialImport(createdHome, createdSettings, createdFolder, userId);
            return StarterSiteImportResult.Failed("The site could not be created: " + ex.Message
                + (cleared ? string.Empty : $" Part of it was left behind: delete '{siteName}' from Content, its Website Settings and its Media folder."));
        }

        // The router answers from a cache of those routing rows, which stays stale until it is refreshed.
        // This runs outside any write scope: asked for inside one, the branch walk waits on the write lock that
        // scope holds and the import never finishes.
        if (branchRoot is { } root)
        {
            try
            {
                await _urls.CreateOrUpdateUrlSegmentsWithDescendantsAsync(root).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "The URLs of starter site {Kit} could not be refreshed", kit.Id);
            }
        }

        return imported;
    }

    /// <summary>
    /// Deletes what a failed import created: the new home page and its pages, its Website Settings (with their
    /// folders, theme and navigation) and its media folder. Only items this import made are passed in, never
    /// anything that was on the site before. True when everything that was created is gone.
    /// </summary>
    private bool RemovePartialImport(IContent? home, IContent? settings, IMedia? folder, int userId)
    {
        bool cleared = true;
        foreach (IContent node in new[] { home, settings }.OfType<IContent>())
        {
            try
            {
                cleared &= _content.Delete(node, userId).Success;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "The partly created starter site node {Key} could not be removed", node.Key);
                cleared = false;
            }
        }

        if (folder is not null)
        {
            try
            {
                cleared &= _media.Delete(folder, userId).Success;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "The partly created starter site media folder {Key} could not be removed", folder.Key);
                cleared = false;
            }
        }

        return cleared;
    }

    private void CreatePage(BlueprintPage page, int parentId, string siteName, string culture, int userId, BlueprintReferences refs, List<(BlueprintPage, IContent)> created)
    {
        string alias = page.Type switch
        {
            BlueprintPage.HomeType => SiteBuilderAliases.HomeDocumentType,
            BlueprintPage.ArticleType => SiteBuilderAliases.ArticleDocumentType,
            _ => SiteBuilderAliases.PageDocumentType,
        };
        string name = page.Type == BlueprintPage.HomeType ? siteName : page.Name.Replace(BlueprintTokens.SiteName, siteName, StringComparison.Ordinal);
        IContent content = _content.Create(name, parentId, alias, userId);
        CultureContent.SetName(content, name, culture);
        _content.Save(content, userId);
        refs.Pages[page.Ref] = content.Key;
        refs.PageNames[page.Ref] = name;
        created.Add((page, content));
        foreach (BlueprintPage child in page.Children)
        {
            CreatePage(child, content.Id, siteName, culture, userId, refs, created);
        }
    }

    private IContent? ExistingWebsiteNode(IContent settings, IContent navigation, BlueprintSettingsNode node)
    {
        string? picker = node.Ref switch
        {
            KitHeaderFooter.HeaderRef when node.Type == BlueprintSettingsNode.HeaderType => SiteBuilderAliases.WebsiteHeader,
            KitHeaderFooter.FooterRef when node.Type == BlueprintSettingsNode.FooterType => SiteBuilderAliases.WebsiteFooter,
            _ => null,
        };
        if (picker is null || !settings.Properties.Contains(picker) ||
            WebsiteSettingsProvisioner.ParseKey(settings.GetValue<string>(picker)) is not { } key)
        {
            return null;
        }

        // Looked up among the website's Navigation (IContentService.GetById(Guid) differs between Umbraco 17 and 18).
        return _content.GetPagedChildren(navigation.Id, 0, 500, out _)
            .FirstOrDefault(c => c.Key == key && !c.Trashed && c.ContentType.Alias == SettingsNodeAlias(node.Type));
    }

    private IContent LinkNewSettings(IContent home, string siteName, int userId)
    {
        IContent settings = _websiteSettings.CreateSiteSettings(siteName, userId, publish: false, headerAndFooter: false);
        home.SetValue(SiteBuilderAliases.SiteSettings, WebsiteSettingsProvisioner.Udi(settings.Key));
        return settings;
    }

    private static void ApplyValues(BlueprintPage page, IContent content, IBlueprintSchema schema, BlueprintValueConverter converter, BlueprintReferences refs, string culture, IContent? settings = null)
    {
        BlueprintContentType? type = schema.Get(content.ContentType.Alias);
        if (type is null)
        {
            refs.Warnings.Add($"Document type '{content.ContentType.Alias}' is missing.");
            return;
        }

        BlueprintContentType? settingsType = settings is null ? null : schema.Get(settings.ContentType.Alias);
        foreach ((string alias, JsonNode? value) in page.Values)
        {
            if (type.Properties.TryGetValue(alias, out BlueprintProperty? property))
            {
                CultureContent.SetValue(content, alias, converter.DocumentValue(property, value), culture);
            }
            else if (settings is not null && settingsType is not null && settingsType.Properties.TryGetValue(alias, out BlueprintProperty? setting))
            {
                settings.SetValue(alias, converter.DocumentValue(setting, value));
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

    private static string SettingsNodeAlias(string type) => type switch
    {
        BlueprintSettingsNode.MenuType => SiteBuilderAliases.MenuDocumentType,
        BlueprintSettingsNode.HeaderType => SiteBuilderAliases.HeaderDocumentType,
        BlueprintSettingsNode.FooterType => SiteBuilderAliases.FooterDocumentType,
        _ => throw new InvalidDataException($"Unknown settings type '{type}'."),
    };

    private static void ApplySettingsValues(BlueprintSettingsNode node, IContent content, IBlueprintSchema schema, BlueprintValueConverter converter, BlueprintReferences refs)
    {
        BlueprintContentType? type = schema.Get(content.ContentType.Alias);
        if (type is null)
        {
            refs.Warnings.Add($"Document type '{content.ContentType.Alias}' is missing.");
            return;
        }

        foreach ((string alias, JsonNode? value) in node.Values)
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
    }

    private ThemeDefinition? ResolveTheme(string themeId) =>
        _themes.All.FirstOrDefault(t => string.Equals(t.Metadata.Id, themeId, StringComparison.Ordinal));

    /// <summary>Accepts "example.com", "www.example.com", "localhost:5000" or a URL; returns the host[:port] or null.</summary>
    internal static string? NormalizeHost(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string candidate = value.Trim();
        if (!candidate.Contains("://", StringComparison.Ordinal))
        {
            candidate = "https://" + candidate;
        }

        if (!Uri.TryCreate(candidate, UriKind.Absolute, out Uri? uri) || !HostPattern().IsMatch(uri.Host) ||
            uri.AbsolutePath is not ("/" or "") || !string.IsNullOrEmpty(uri.Query))
        {
            return null;
        }

        return uri.IsDefaultPort ? uri.Host : uri.Host + ":" + uri.Port;
    }

    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?(\.[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?)*$", RegexOptions.CultureInvariant)]
    private static partial Regex HostPattern();

    /// <summary>
    /// ADR-0020: a new site's theme is seeded by writing the preset onto the Theme node's <b>native</b>
    /// properties, so the design tabs open on the values the site actually uses. The derived <c>design</c>
    /// snapshot is left to <c>ThemeNotificationHandler</c>, which projects it on save and stays its only writer;
    /// seeding it here as well would leave two writers and let the snapshot drift from the tabs.
    /// <para>
    /// A preset that carried a part of the recipe no native property owns yet could not be seeded this way, so
    /// the snapshot is written as a fallback when the native properties are not installed (a host whose schema
    /// install has not run). <c>StarterSiteThemeSeedTests</c> holds every preset to the native route.
    /// </para>
    /// </summary>
    internal static void SeedThemeDesign(IContent themeNode, ThemeRecipe recipe)
    {
        bool wroteNative = false;
        foreach ((string alias, string? value) in ThemeRecipeProjection.Flatten(recipe))
        {
            if (value is null || !themeNode.HasProperty(alias))
            {
                continue;
            }

            themeNode.SetValue(alias, ThemeChoiceValues.ToStored(alias, value));
            wroteNative = true;
        }

        if (!wroteNative)
        {
            themeNode.SetValue(SiteBuilderAliases.ThemeDesign, recipe.ToJson());
        }
    }

}
