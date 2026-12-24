using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.StarterSites.Showcase;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Cms.Core.Strings;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Provisioning;

/// <summary>A website (Home at the root) that can be cloned.</summary>
public sealed record ProvisionableSite(Guid HomeKey, string Name, IReadOnlyList<string> Domains, string? SettingsName, int Pages);

/// <summary>Clone a website: a new, independent copy of its pages and its own settings (with Navigation and Designs).</summary>
public sealed record SiteCloneRequest(
    Guid SourceHomeKey,
    string SiteName,
    IReadOnlyList<string>? Hostnames = null,
    string? PrimaryDomain = null,
    IReadOnlyList<string>? StagingDomains = null,
    bool CreateEditorGroup = false);

public sealed record SiteProvisioningResult(
    bool Success,
    Guid? HomeKey,
    Guid? SettingsKey,
    int PagesCopied,
    int SettingsNodesCopied,
    string? EditorGroup,
    IReadOnlyList<string> Warnings,
    string? Error = null)
{
    public static SiteProvisioningResult Failed(string error) => new(false, null, null, 0, 0, null, [], error);
}

/// <summary>An editor group limited to one website.</summary>
public sealed record EditorGroupResult(bool Success, string? Alias, string? Name, string? Error = null);

/// <summary>
/// SK-08.5 site provisioning: clone a website with its settings, assign its domains and give it its own
/// editor group. Nothing of the source site changes.
/// </summary>
public interface ISiteProvisioningService
{
    Task<IReadOnlyList<ProvisionableSite>> ListSitesAsync();

    Task<SiteProvisioningResult> CloneAsync(SiteCloneRequest request, int userId, Guid userKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates "{Site} Editors": content and media sections, the permissions of Umbraco's Editors group,
    /// starting at the site's Home (and <paramref name="mediaStartKey"/> when given). The site's settings
    /// stay with administrators.
    /// </summary>
    Task<EditorGroupResult> CreateEditorGroupAsync(Guid homeKey, Guid userKey, Guid? mediaStartKey = null, CancellationToken cancellationToken = default);
}

public sealed partial class SiteProvisioningService : ISiteProvisioningService
{
    private const int PageSize = 500;
    private static readonly string[] EditorSections = ["content", "media"];

    // The permissions Umbraco's own Editors group has; used when that group was removed or changed.
    private static readonly string[] DefaultEditorPermissions =
    [
        "Umb.Document.Read", "Umb.Document.Create", "Umb.Document.Update", "Umb.Document.Delete", "Umb.Document.Publish",
        "Umb.Document.Unpublish", "Umb.Document.Sort", "Umb.Document.Move", "Umb.Document.Duplicate", "Umb.Document.Rollback",
        "Umb.Document.CreateBlueprint", "Umb.Document.Notifications", "Umb.Document.PropertyValue.Read", "Umb.Document.PropertyValue.Write",
    ];

    private readonly IContentService _content;
    private readonly IDomainService _domains;
    private readonly ILanguageService _languages;
    private readonly IUserGroupService _groups;
    private readonly IIdKeyMap _idKeys;
    private readonly IShortStringHelper _shortStrings;
    private readonly ICoreScopeProvider _scopes;
    private readonly IDocumentUrlService _urls;
    private readonly IWebsiteSettingsProvisioner _settings;
    private readonly IShowcaseInstaller _showcase;
    private readonly ILogger<SiteProvisioningService> _logger;

    public SiteProvisioningService(
        IContentService content,
        IDomainService domains,
        ILanguageService languages,
        IUserGroupService groups,
        IIdKeyMap idKeys,
        IShortStringHelper shortStrings,
        ICoreScopeProvider scopes,
        IDocumentUrlService urls,
        IWebsiteSettingsProvisioner settings,
        IShowcaseInstaller showcase,
        ILogger<SiteProvisioningService> logger)
    {
        _content = content;
        _domains = domains;
        _languages = languages;
        _groups = groups;
        _idKeys = idKeys;
        _shortStrings = shortStrings;
        _scopes = scopes;
        _urls = urls;
        _settings = settings;
        _showcase = showcase;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ProvisionableSite>> ListSitesAsync()
    {
        List<ProvisionableSite> sites = [];
        foreach (IContent home in _content.GetRootContent().Where(c => !c.Trashed && IsType(c, SiteBuilderAliases.HomeDocumentType)).OrderBy(c => c.SortOrder))
        {
            IEnumerable<IDomain> domains = await _domains.GetAssignedDomainsAsync(home.Key, includeWildcards: false).ConfigureAwait(false);
            sites.Add(new ProvisionableSite(
                home.Key,
                home.Name ?? "Website",
                domains.Select(d => d.DomainName).ToArray(),
                _settings.LinkedSettings(home)?.Name,
                1 + (int)_content.CountDescendants(home.Id)));
        }

        return sites;
    }

    public async Task<SiteProvisioningResult> CloneAsync(SiteCloneRequest request, int userId, Guid userKey, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        string name = (request.SiteName ?? string.Empty).Trim();
        if (name.Length is 0 or > 100)
        {
            return SiteProvisioningResult.Failed("Please enter a site name (up to 100 characters).");
        }

        if (ById(request.SourceHomeKey) is not { Trashed: false, Level: 1 } source || !IsType(source, SiteBuilderAliases.HomeDocumentType))
        {
            return SiteProvisioningResult.Failed("Choose the website to copy.");
        }

        if (ValidateDomains(request, out List<string> hosts, out string? primary, out List<string> staging) is { } domainError)
        {
            return SiteProvisioningResult.Failed(domainError);
        }

        List<string> warnings = [];
        string sourceName = source.Name ?? string.Empty;
        Guid? branchRoot = null;
        SiteProvisioningResult result;
        try
        {
            using ICoreScope scope = _scopes.CreateCoreScope();
            IContent root = _settings.EnsureSettingsRoot(userId);
            IContent? sourceSettings = _settings.LinkedSettings(source);

            // 1. Copy the page tree and the site's own settings (Navigation and Designs come along).
            IContent home = _content.Copy(source, Constants.System.Root, relateToOriginal: false, recursive: true, userId)
                ?? throw new InvalidOperationException("The pages could not be copied.");
            List<(IContent Source, IContent Copy)> pages = Pair(source, home, warnings);

            // The Component Showcase belongs to the website it was installed on: the ownership record names
            // that site's nodes, so copies of it would be demonstration pages no record owns — never removable,
            // never upgraded, and counted against the original. Leave them out of the copy.
            int showcasePages = DropCopiedShowcase(source, pages, userId);
            if (showcasePages > 0)
            {
                warnings.Add($"The Component Showcase ({showcasePages} pages) was not copied. Install it on \"{name}\" from Getting Started when you want it.");
            }

            List<(IContent Source, IContent Copy)> settingsNodes = [];
            IContent settings;
            if (sourceSettings is not null && !IsType(sourceSettings, SiteBuilderAliases.GlobalSettingsDocumentType))
            {
                settings = _content.Copy(sourceSettings, root.Id, relateToOriginal: false, recursive: true, userId)
                    ?? throw new InvalidOperationException("The website's settings could not be copied.");
                settingsNodes = Pair(sourceSettings, settings, warnings);
            }
            else
            {
                settings = _settings.CreateSiteSettings(name, userId, publish: false);
                warnings.Add($"\"{sourceName}\" has no settings of its own; the copy starts with new, empty settings.");
            }

            // 2. Point everything at the copies: settings link, menus, headers, footers, themes, page links.
            Dictionary<Guid, Guid> map = pages.Concat(settingsNodes).ToDictionary(p => p.Source.Key, p => p.Copy.Key);
            if (sourceSettings is not null)
            {
                map[sourceSettings.Key] = settings.Key;
            }

            foreach ((_, IContent copy) in settingsNodes.Concat(pages))
            {
                RemapValues(copy, map);
                CultureContent.Rename(copy, current => Rename(current, sourceName, name));
            }

            settings.Name = name;
            settings.SetValue(SiteBuilderAliases.SiteName, name);
            settings.SetValue(SiteBuilderAliases.PrimaryDomain, primary ?? string.Empty);
            settings.SetValue(SiteBuilderAliases.StagingDomains, string.Join('\n', staging));
            CultureContent.Rename(home, _ => name);
            home.SetValue(SiteBuilderAliases.SiteSettings, WebsiteSettingsProvisioner.Udi(settings.Key));

            // Settings first, then Home (its settings link decides which menus and themes its pages may use), then pages.
            foreach (IContent copy in settingsNodes.Count > 0 ? settingsNodes.Select(p => p.Copy) : [settings])
            {
                Save(copy, userId);
            }

            foreach ((_, IContent copy) in pages)
            {
                Save(copy, userId);
            }

            // 3. Publish what was published in the source, parents first.
            List<IContent> routable = [];
            foreach ((IContent original, IContent copy) in settingsNodes.Concat(pages))
            {
                if (PublishedContentCompat.IsPublished(original))
                {
                    IContent target = _content.GetById(copy.Id) ?? copy;
                    PublishResult published = _content.Publish(target, ["*"], userId);
                    if (published.Success)
                    {
                        routable.Add(target);
                    }
                    else
                    {
                        warnings.Add($"\"{copy.Name}\" was copied but not published ({published.Result}).");
                    }
                }
            }

            // Publishing through IContentService does not write the routing table that IDocumentUrlService owns,
            // so a copied page answers 404 until the next full rebuild. Register the segments here.
            if (routable.Count > 0)
            {
                await _urls.CreateOrUpdateUrlSegmentsAsync(routable).ConfigureAwait(false);
                branchRoot = routable[0].Key;
            }

            if (settingsNodes.Count == 0)
            {
                _content.Publish(settings, ["*"], userId);
                _settings.EnsureFolders(settings, userId);
            }

            _settings.EnsureSettingsRootLast(userId);

            // 4. Domains
            if (hosts.Count > 0)
            {
                string iso = await _languages.GetDefaultIsoCodeAsync().ConfigureAwait(false);
                Attempt<DomainUpdateResult, DomainOperationStatus> assigned = await _domains.UpdateDomainsAsync(
                        home.Key,
                        new DomainsUpdateModel { Domains = hosts.Select(h => new DomainModel { DomainName = h, IsoCode = iso }).ToArray() })
                    .ConfigureAwait(false);
                if (!assigned.Success)
                {
                    warnings.Add($"The domains could not be assigned ({assigned.Status}). Assign them in Content › {name} › Culture and Hostnames.");
                }
            }

            scope.Complete();

            // 5. Editor group (after the copy is committed; a failure here never undoes the copy).
            string? group = null;
            if (request.CreateEditorGroup)
            {
                EditorGroupResult created = await CreateEditorGroupAsync(home.Key, userKey, null, cancellationToken).ConfigureAwait(false);
                group = created.Name;
                if (!created.Success)
                {
                    warnings.Add(created.Error ?? "The editor group could not be created.");
                }
            }

            _logger.LogInformation(
                "Website {Source} cloned as {Name}: {Pages} pages, {Settings} settings nodes, domains {Domains}",
                sourceName,
                name,
                pages.Count,
                settingsNodes.Count,
                string.Join(", ", hosts));
            result = new SiteProvisioningResult(true, home.Key, settings.Key, pages.Count, settingsNodes.Count, group, warnings);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Website {Source} could not be cloned", sourceName);
            return SiteProvisioningResult.Failed("The website could not be copied: " + ex.Message);
        }

        // The router answers from a cache of those routing rows, which stays stale until it is refreshed.
        // This runs once the write scope has closed: asked for inside it, the branch walk waits on the write
        // lock the scope still holds and the copy never finishes.
        if (branchRoot is { } branch)
        {
            try
            {
                await _urls.CreateOrUpdateUrlSegmentsWithDescendantsAsync(branch).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "The URLs of the copy of {Source} could not be refreshed", sourceName);
            }
        }

        return result;
    }

    public async Task<EditorGroupResult> CreateEditorGroupAsync(Guid homeKey, Guid userKey, Guid? mediaStartKey = null, CancellationToken cancellationToken = default)
    {
        if (ById(homeKey) is not { Trashed: false } home || !IsType(home, SiteBuilderAliases.HomeDocumentType))
        {
            return new EditorGroupResult(false, null, null, "The website was not found.");
        }

        string siteName = home.Name ?? "Website";
        string baseAlias = _shortStrings.CleanStringForSafeAlias("umbfy " + siteName + " editors");
        string alias = baseAlias;
        for (int i = 2; await _groups.GetAsync(alias).ConfigureAwait(false) is not null; i++)
        {
            alias = baseAlias + i;
        }

        IUserGroup? template = await _groups.GetAsync(Constants.Security.EditorGroupKey).ConfigureAwait(false);
        UserGroup group = new(_shortStrings)
        {
            Alias = alias,
            Name = alias == baseAlias ? $"{siteName} Editors" : $"{siteName} Editors ({alias[baseAlias.Length..]})",
            Icon = "icon-users",
            StartContentId = home.Id,
            HasAccessToAllLanguages = true,
            Permissions = new HashSet<string>(template?.Permissions is { Count: > 0 } p ? p : DefaultEditorPermissions),
        };
        // IMediaService.GetById(Guid) moved in Umbraco 18: map the key to the id (same API on 17 and 18).
        if (mediaStartKey is { } mediaKey && _idKeys.GetIdForKey(mediaKey, UmbracoObjectTypes.Media) is { Success: true } media)
        {
            group.StartMediaId = media.Result;
        }

        foreach (string section in EditorSections)
        {
            group.AddAllowedSection(section);
        }

        Attempt<IUserGroup, UserGroupOperationStatus> result = await _groups.CreateAsync(group, userKey, []).ConfigureAwait(false);
        if (!result.Success)
        {
            return new EditorGroupResult(false, null, null, $"The editor group could not be created ({result.Status}).");
        }

        _logger.LogInformation("Created editor group {Group} for {Site}", group.Name, siteName);
        return new EditorGroupResult(true, group.Alias, group.Name);
    }

    /// <summary>Checks and normalises the requested domains; returns an error message or null.</summary>
    private string? ValidateDomains(SiteCloneRequest request, out List<string> hosts, out string? primary, out List<string> staging)
    {
        hosts = [];
        staging = [];
        primary = null;
        foreach (string raw in (request.Hostnames ?? []).Where(h => !string.IsNullOrWhiteSpace(h)))
        {
            if (StarterSiteImporter.NormalizeHost(raw) is not { } host)
            {
                return $"\"{raw.Trim()}\" is not a valid domain. Use a name like www.example.com.";
            }

            if (_domains.Exists(host))
            {
                return $"The domain \"{host}\" is already used by another website.";
            }

            if (!hosts.Contains(host, StringComparer.OrdinalIgnoreCase))
            {
                hosts.Add(host);
            }
        }

        if (!string.IsNullOrWhiteSpace(request.PrimaryDomain))
        {
            primary = UmbfySiteDomains.NormalizeOrigin(request.PrimaryDomain);
            if (primary is null)
            {
                return $"\"{request.PrimaryDomain.Trim()}\" is not a valid primary domain. Use a domain such as https://www.example.com.";
            }
        }
        else if (hosts.FirstOrDefault(h => !h.StartsWith("localhost", StringComparison.OrdinalIgnoreCase)) is { } first)
        {
            primary = UmbfySiteDomains.NormalizeOrigin(first);
        }

        foreach (string raw in (request.StagingDomains ?? []).Select(s => s.Trim()).Where(s => s.Length > 0))
        {
            if (!StagingPattern().IsMatch(raw))
            {
                return $"\"{raw}\" is not a valid test or staging domain. Use a name like staging.example.com or *.azurewebsites.net.";
            }

            staging.Add(raw.ToLowerInvariant());
        }

        return null;
    }

    /// <summary>Source and copy, node by node in tree order (parents before children).</summary>
    /// <summary>
    /// Deletes the copies of the source site's showcase pages and drops them from the pairs, so nothing further
    /// in the clone remaps, saves or publishes them. Returns how many pages went.
    /// </summary>
    private int DropCopiedShowcase(IContent source, List<(IContent Source, IContent Copy)> pages, int userId)
    {
        HashSet<Guid> owned = [.. _showcase.OwnedPages(source.Key)];
        if (owned.Count == 0)
        {
            return 0;
        }

        List<IContent> copies = [.. pages.Where(p => owned.Contains(p.Source.Key)).Select(p => p.Copy)];
        if (copies.Count == 0)
        {
            return 0;
        }

        // Deepest first, so each copy goes before the copy it sits under.
        foreach (IContent copy in copies.OrderByDescending(c => c.Level))
        {
            if (_content.GetById(copy.Id) is { } live)
            {
                _content.Delete(live, userId);
            }
        }

        pages.RemoveAll(p => owned.Contains(p.Source.Key));
        return copies.Count;
    }

    private List<(IContent Source, IContent Copy)> Pair(IContent source, IContent copy, List<string> warnings)
    {
        List<(IContent, IContent)> pairs = [(source, copy)];
        IContent[] sourceChildren = Children(source).ToArray();
        IContent[] copyChildren = Children(copy).ToArray();
        if (sourceChildren.Length != copyChildren.Length)
        {
            warnings.Add($"\"{source.Name}\" has {sourceChildren.Length} sub pages but its copy has {copyChildren.Length}; links to the missing ones still point at the original.");
        }

        for (int i = 0; i < Math.Min(sourceChildren.Length, copyChildren.Length); i++)
        {
            pairs.AddRange(Pair(sourceChildren[i], copyChildren[i], warnings));
        }

        return pairs;
    }

    private static void RemapValues(IContent content, IReadOnlyDictionary<Guid, Guid> map)
    {
        foreach (IProperty property in content.Properties)
        {
            foreach (IPropertyValue value in property.Values.ToArray())
            {
                if (value.EditedValue is string edited && DocumentKeyRemapper.Remap(edited, map) is var remapped && !ReferenceEquals(remapped, edited))
                {
                    content.SetValue(property.Alias, remapped, value.Culture, value.Segment);
                }
            }
        }
    }

    /// <summary>"CampCo theme" → "Northwind theme" when the source site is called CampCo.</summary>
    internal static string? Rename(string? current, string sourceName, string newName) =>
        current is not null && sourceName.Length > 0 && current.StartsWith(sourceName, StringComparison.Ordinal)
            ? newName + current[sourceName.Length..]
            : current;

    private void Save(IContent content, int userId)
    {
        OperationResult saved = _content.Save(content, userId);
        if (!saved.Success)
        {
            string reason = string.Join(" ", saved.EventMessages?.GetAll().Select(m => m.Message) ?? []);
            throw new InvalidOperationException($"\"{content.Name}\" could not be saved. {reason}".Trim());
        }
    }

    private IEnumerable<IContent> Children(IContent parent)
    {
        long page = 0;
        long total;
        do
        {
            foreach (IContent child in _content.GetPagedChildren(parent.Id, page, PageSize, out total).OrderBy(c => c.SortOrder))
            {
                yield return child;
            }

            page++;
        }
        while (page * PageSize < total);
    }

    private IContent? ById(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }

    private static bool IsType(IContent content, string alias) =>
        string.Equals(content.ContentType.Alias, alias, StringComparison.Ordinal);

    [GeneratedRegex(@"^(\*\.)?[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?(\.[a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?)*(:\d{1,5})?$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex StagingPattern();
}
