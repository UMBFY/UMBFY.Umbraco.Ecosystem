using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

/// <summary>Outcome of moving pre-0.13 sites to Website Settings.</summary>
public sealed record WebsiteSettingsUpgradeResult(int SitesLinked, int SitesPending, bool LegacyPropertiesRemoved, IReadOnlyList<string> Messages)
{
    /// <summary>Nothing left to do: every site has its own settings and Home no longer holds configuration.</summary>
    public bool IsComplete => SitesPending == 0 && LegacyPropertiesRemoved;
}

/// <summary>The Navigation and Designs folders of a Site Settings (or Global Defaults) node.</summary>
public sealed record SettingsFolders(IContent Navigation, IContent Designs);

/// <summary>Outcome of organising the settings tree into Navigation and Designs folders.</summary>
public sealed record ConfigurationOrganizeResult(int FoldersCreated, int NodesMoved, IReadOnlyList<string> Messages);

/// <summary>Creates and maintains the Website Settings tree ("Global Configuration" in the backoffice).</summary>
public interface IWebsiteSettingsProvisioner
{
    /// <summary>Ensures the published "Website Settings" root and "Global Defaults" exist; returns the root.</summary>
    IContent EnsureSettingsRoot(int userId = WebsiteSettingsProvisioner.SystemUserId);

    /// <summary>The Website Settings root, if it exists (not in the recycle bin).</summary>
    IContent? FindSettingsRoot();

    /// <summary>The Global Defaults node under the root, if it exists.</summary>
    IContent? FindGlobalDefaults(IContent root);

    /// <summary>Creates (and publishes) a Site Settings node for a website.</summary>
    IContent CreateSiteSettings(string siteName, int userId = WebsiteSettingsProvisioner.SystemUserId, bool publish = true);

    /// <summary>
    /// Ensures the Navigation and Designs folders under a Site Settings or Global Defaults node. New folders
    /// are published when <paramref name="publish"/> is set and the settings node itself is published.
    /// </summary>
    SettingsFolders EnsureFolders(IContent settings, int userId = WebsiteSettingsProvisioner.SystemUserId, bool publish = true);

    /// <summary>
    /// Gives every Site Settings and Global Defaults node its Navigation and Designs folders and moves
    /// existing menus, headers and footers (Navigation) and themes (Designs) into them. Keys never change,
    /// so every picker keeps working. Idempotent and safe to run on every start.
    /// </summary>
    ConfigurationOrganizeResult OrganizeConfiguration(int userId = WebsiteSettingsProvisioner.SystemUserId);

    /// <summary>True when the parent of a new folder already has a folder of the same type.</summary>
    bool SiblingFolderExists(IContent folder);

    /// <summary>The Site Settings node a Home points at (draft value), if any.</summary>
    IContent? LinkedSettings(IContent home);

    /// <summary>Home nodes (not in the recycle bin) whose Website Settings is the given node.</summary>
    IReadOnlyList<IContent> SitesUsing(IContent settings);

    /// <summary>Keeps "Website Settings" after the websites, so "/" never resolves to it.</summary>
    void EnsureSettingsRootLast(int userId = WebsiteSettingsProvisioner.SystemUserId);

    /// <summary>
    /// Checks the Menu, Header and Footer pickers of <paramref name="content"/>: a pick must be of the
    /// right type and belong to the same website's settings (or to Global Defaults). Returns the message
    /// to show the editor, or null when everything is fine.
    /// </summary>
    string? PickScopeProblem(IContent content);

    /// <summary>
    /// Gives every pre-0.13 site its own Site Settings node (values copied from Home) and removes the
    /// moved properties from Home once every site's published version points at its settings.
    /// Idempotent and safe to run on every start.
    /// </summary>
    Task<WebsiteSettingsUpgradeResult> UpgradeExistingSitesAsync(int userId = WebsiteSettingsProvisioner.SystemUserId);
}

public sealed class WebsiteSettingsProvisioner : IWebsiteSettingsProvisioner
{
    /// <summary>The "system" user (-1) used for changes the package makes itself.</summary>
    public const int SystemUserId = -1;

    private const int PageSize = 200;

    /// <summary>Name of the settings root for new installs (the backoffice calls the tree "Global Configuration").</summary>
    public const string RootName = "Global Configuration";

    /// <summary>The settings root's name before 0.23; renamed by <see cref="OrganizeConfiguration"/>.</summary>
    internal const string LegacyRootName = "Website Settings";

    public const string NavigationFolderName = "Navigation";
    public const string DesignsFolderName = "Designs";
    private static readonly string[] Toggles = [SiteBuilderAliases.ShowBreadcrumbs, SiteBuilderAliases.StickyHeader, SiteBuilderAliases.RedirectToPrimaryDomain];

    private readonly IContentService _content;
    private readonly IContentTypeService _contentTypes;
    private readonly IIdKeyMap _idKeys;
    private readonly ILogger<WebsiteSettingsProvisioner> _logger;

    public WebsiteSettingsProvisioner(IContentService content, IContentTypeService contentTypes, IIdKeyMap idKeys, ILogger<WebsiteSettingsProvisioner> logger)
    {
        _content = content;
        _contentTypes = contentTypes;
        _idKeys = idKeys;
        _logger = logger;
    }

    public IContent? FindSettingsRoot()
    {
        IContent? root = ById(SiteBuilderAliases.SettingsRootContentKey);
        return root is { Trashed: false }
            ? root
            : _content.GetRootContent().FirstOrDefault(c => !c.Trashed && IsType(c, SiteBuilderAliases.SettingsRootDocumentType));
    }

    public IContent? FindGlobalDefaults(IContent root)
    {
        IContent? global = ById(SiteBuilderAliases.GlobalDefaultsContentKey);
        return global is { Trashed: false }
            ? global
            : Children(root).FirstOrDefault(c => IsType(c, SiteBuilderAliases.GlobalSettingsDocumentType));
    }

    public IContent EnsureSettingsRoot(int userId = WebsiteSettingsProvisioner.SystemUserId)
    {
        IContent? root = FindSettingsRoot();

        if (root is null)
        {
            root = _content.Create(RootName, Constants.System.Root, SiteBuilderAliases.SettingsRootDocumentType, userId);
            root.Key = SiteBuilderAliases.SettingsRootContentKey;
            _content.Save(root, userId);
            _logger.LogInformation("Created the Website Settings root");
        }

        PublishIfNeeded(root, userId);

        IContent? global = FindGlobalDefaults(root);
        bool newGlobal = global is null;
        if (global is null)
        {
            global = _content.Create("Global Defaults", root, SiteBuilderAliases.GlobalSettingsDocumentType, userId);
            global.Key = SiteBuilderAliases.GlobalDefaultsContentKey;
            SetToggles(global, null);
            _content.Save(global, userId);
            _logger.LogInformation("Created Global Defaults");
        }

        PublishIfNeeded(global, userId);
        if (FoldersInstalled())
        {
            SettingsFolders folders = EnsureFolders(global, userId);
            if (newGlobal)
            {
                EnsureDefaultHeaderAndFooter(global, folders.Navigation, userId);
            }
        }

        EnsureSettingsRootLast(userId);
        return root;
    }

    /// <summary>
    /// SK-08.10: a new Global Defaults gets a "Website header" and "Website footer" (the built-in defaults) and picks
    /// them, so editors always have a header and footer to open in Navigation.
    /// </summary>
    private void EnsureDefaultHeaderAndFooter(IContent global, IContent navigation, int userId)
    {
        bool changed = false;
        foreach ((string picker, string type, string name) in new[]
                 {
                     (SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType, "Website header"),
                     (SiteBuilderAliases.WebsiteFooter, SiteBuilderAliases.FooterDocumentType, "Website footer"),
                 })
        {
            if (!global.Properties.Contains(picker) || _contentTypes.Get(type) is null ||
                !string.IsNullOrWhiteSpace(global.GetValue<string>(picker)))
            {
                continue;
            }

            IContent node = _content.Create(name, navigation.Id, type, userId);
            _content.Save(node, userId);
            PublishIfNeeded(node, userId);
            global.SetValue(picker, Udi(node.Key));
            changed = true;
        }

        if (changed)
        {
            _content.Save(global, userId);
            PublishIfNeeded(global, userId);
        }
    }

    public IContent CreateSiteSettings(string siteName, int userId = WebsiteSettingsProvisioner.SystemUserId, bool publish = true)
    {
        IContent root = EnsureSettingsRoot(userId);
        string name = string.IsNullOrWhiteSpace(siteName) ? "Website" : siteName.Trim();
        IContent settings = _content.Create(name, root, SiteBuilderAliases.SiteSettingsDocumentType, userId);
        settings.SetValue(SiteBuilderAliases.SiteName, name);
        SetToggles(settings, null);
        _content.Save(settings, userId);
        if (publish)
        {
            PublishIfNeeded(settings, userId);
        }

        if (FoldersInstalled())
        {
            EnsureFolders(settings, userId, publish);
        }

        return settings;
    }

    public SettingsFolders EnsureFolders(IContent settings, int userId = WebsiteSettingsProvisioner.SystemUserId, bool publish = true)
    {
        ArgumentNullException.ThrowIfNull(settings);
        List<IContent> children = Children(settings).Where(c => !c.Trashed).ToList();
        IContent navigation = EnsureFolder(settings, children, SiteBuilderAliases.NavigationFolderDocumentType, NavigationFolderName, 0, userId, publish);
        IContent designs = EnsureFolder(settings, children, SiteBuilderAliases.DesignsFolderDocumentType, DesignsFolderName, 1, userId, publish);
        return new SettingsFolders(navigation, designs);
    }

    public ConfigurationOrganizeResult OrganizeConfiguration(int userId = WebsiteSettingsProvisioner.SystemUserId)
    {
        List<string> messages = [];
        if (!FoldersInstalled() || FindSettingsRoot() is not { } root)
        {
            return new ConfigurationOrganizeResult(0, 0, messages);
        }

        if (string.Equals(root.Name, LegacyRootName, StringComparison.Ordinal))
        {
            bool live = PublishedContentCompat.IsPublished(root) && !PublishedContentCompat.HasDraftChanges(root);
            root.Name = RootName;
            _content.Save(root, userId);
            if (live)
            {
                PublishIfNeeded(root, userId);
            }

            messages.Add($"\"{LegacyRootName}\" is now called \"{RootName}\".");
        }

        int folders = 0;
        int moved = 0;
        foreach (IContent settings in Children(root).Where(c => !c.Trashed && IsSettingsNode(c)).ToList())
        {
            int before = Children(settings).Count(c => IsFolder(c));
            SettingsFolders target = EnsureFolders(settings, userId);
            folders += Math.Max(0, Children(settings).Count(c => IsFolder(c)) - before);

            foreach (IContent child in Children(settings).Where(c => !c.Trashed).ToList())
            {
                IContent? destination = child.ContentType.Alias switch
                {
                    SiteBuilderAliases.MenuDocumentType or SiteBuilderAliases.HeaderDocumentType or SiteBuilderAliases.FooterDocumentType => target.Navigation,
                    SiteBuilderAliases.ThemeDocumentType => target.Designs,
                    _ => null,
                };
                if (destination is null)
                {
                    continue;
                }

                try
                {
                    // A move keeps the key and the published state, so pickers and live pages are unaffected.
                    _content.Move(child, destination.Id, userId);
                    moved++;
                }
                catch (Exception ex) when (ex is not OutOfMemoryException)
                {
                    _logger.LogWarning(ex, "{Name} could not be moved into {Folder}", child.Name, destination.Name);
                    messages.Add($"\"{child.Name}\" could not be moved into {settings.Name} › {destination.Name}: {ex.Message}");
                }
            }
        }

        if (folders > 0 || moved > 0)
        {
            messages.Add($"Global Configuration organised: {folders} folder(s) created, {moved} menu/header/footer/theme node(s) moved into Navigation and Designs.");
        }

        return new ConfigurationOrganizeResult(folders, moved, messages);
    }

    private IContent EnsureFolder(IContent settings, IReadOnlyList<IContent> children, string alias, string name, int sortOrder, int userId, bool publish)
    {
        IContent? folder = children.FirstOrDefault(c => IsType(c, alias));
        if (folder is null)
        {
            folder = _content.Create(name, settings.Id, alias, userId);
            folder.SortOrder = sortOrder;
            _content.Save(folder, userId);
        }

        // A folder must be live before the menus and themes inside it can be.
        if (publish && PublishedContentCompat.IsPublished(_content.GetById(settings.Id) ?? settings))
        {
            PublishIfNeeded(folder, userId);
        }

        return folder;
    }

    public bool SiblingFolderExists(IContent folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        return folder.ParentId > 0 && _content.GetById(folder.ParentId) is { } parent &&
               Children(parent).Any(c => c.Id != folder.Id && !c.Trashed && IsType(c, folder.ContentType.Alias));
    }

    private bool FoldersInstalled() =>
        _contentTypes.Get(SiteBuilderAliases.NavigationFolderDocumentType) is not null &&
        _contentTypes.Get(SiteBuilderAliases.DesignsFolderDocumentType) is not null;

    private static bool IsSettingsNode(IContent content) =>
        IsType(content, SiteBuilderAliases.SiteSettingsDocumentType) || IsType(content, SiteBuilderAliases.GlobalSettingsDocumentType);

    internal static bool IsFolder(IContent content) =>
        IsType(content, SiteBuilderAliases.NavigationFolderDocumentType) || IsType(content, SiteBuilderAliases.DesignsFolderDocumentType);

    public IContent? LinkedSettings(IContent home)
    {
        Guid? key = ParseKey(home.GetValue<string>(SiteBuilderAliases.SiteSettings));
        return key is { } k && ById(k) is { Trashed: false } settings ? settings : null;
    }

    public IReadOnlyList<IContent> SitesUsing(IContent settings)
    {
        string udi = Udi(settings.Key);
        return AllHomes().Where(h => string.Equals(h.GetValue<string>(SiteBuilderAliases.SiteSettings)?.Trim(), udi, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    public void EnsureSettingsRootLast(int userId = WebsiteSettingsProvisioner.SystemUserId)
    {
        List<IContent> roots = _content.GetRootContent().Where(c => !c.Trashed).OrderBy(c => c.SortOrder).ToList();
        int index = roots.FindIndex(c => IsType(c, SiteBuilderAliases.SettingsRootDocumentType));
        if (index < 0 || index == roots.Count - 1)
        {
            return;
        }

        IContent settingsRoot = roots[index];
        roots.RemoveAt(index);
        roots.Add(settingsRoot);
        _content.Sort(roots, userId);
    }

    public async Task<WebsiteSettingsUpgradeResult> UpgradeExistingSitesAsync(int userId = WebsiteSettingsProvisioner.SystemUserId)
    {
        List<string> messages = [];
        IContentType? homeType = _contentTypes.Get(SiteBuilderAliases.HomeDocumentType);
        if (homeType is null || _contentTypes.Get(SiteBuilderAliases.SiteSettingsDocumentType) is null)
        {
            return new WebsiteSettingsUpgradeResult(0, 0, false, ["The Website Settings schema is not installed yet."]);
        }

        List<IContent> homes = AllHomes().ToList();
        if (homes.Count > 0)
        {
            EnsureSettingsRoot(userId);
        }

        int linked = 0;
        int pending = 0;
        foreach (IContent home in homes)
        {
            try
            {
                if (LinkedSettings(home) is null)
                {
                    LinkNewSettings(home, userId);
                    linked++;
                    messages.Add($"'{home.Name}' now has its own Website Settings.");
                }

                // The published version must point at the settings before Home's old properties can go.
                IContent current = ById(home.Key) ?? home;
                if (PublishedContentCompat.IsPublished(current) && string.IsNullOrWhiteSpace(current.GetValue<string>(SiteBuilderAliases.SiteSettings, published: true)))
                {
                    pending++;
                    messages.Add($"'{home.Name}' has unpublished changes; its settings link goes live when it is next published.");
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                pending++;
                _logger.LogError(ex, "Website Settings could not be created for {Home}", home.Name);
                messages.Add($"'{home.Name}' could not be upgraded: {ex.Message}");
            }
        }

        bool removed = false;
        if (pending == 0)
        {
            removed = await RemoveLegacyHomePropertiesAsync(homeType).ConfigureAwait(false);
        }

        EnsureSettingsRootLast(userId);
        return new WebsiteSettingsUpgradeResult(linked, pending, removed, messages);
    }

    private void LinkNewSettings(IContent home, int userId)
    {
        bool wasPublished = PublishedContentCompat.IsPublished(home);
        bool hadDraftChanges = PublishedContentCompat.HasDraftChanges(home);
        string name = home.GetValue<string>(SiteBuilderAliases.SiteName, published: wasPublished)?.Trim() is { Length: > 0 } siteName ? siteName : home.Name ?? "Website";

        IContent root = EnsureSettingsRoot(userId);
        IContent settings = _content.Create(name, root, SiteBuilderAliases.SiteSettingsDocumentType, userId);

        // Live values first (published version of Home), so publishing the settings changes nothing on the site.
        CopyLegacyValues(home, settings, published: wasPublished);
        SetToggles(settings, home);
        _content.Save(settings, userId);
        if (wasPublished)
        {
            PublishIfNeeded(settings, userId);
        }

        // Unpublished edits on Home stay unpublished: they become a draft of the settings node.
        if (wasPublished && hadDraftChanges)
        {
            IContent draft = ById(settings.Key) ?? settings;
            CopyLegacyValues(home, draft, published: false);
            _content.Save(draft, userId);
        }

        home.SetValue(SiteBuilderAliases.SiteSettings, Udi(settings.Key));
        _content.Save(home, userId);
        if (wasPublished && !hadDraftChanges)
        {
            // Home had no pending edits, so publishing only makes the settings link live.
            PublishResult result = _content.Publish(home, ["*"], userId);
            if (!result.Success)
            {
                _logger.LogWarning("Home {Home} could not be republished with its settings link: {Status}", home.Name, result.Result);
            }
        }
    }

    private static void CopyLegacyValues(IContent home, IContent settings, bool published)
    {
        foreach (string alias in SiteBuilderAliases.LegacyHomeProperties)
        {
            if (!home.Properties.Contains(alias) || !settings.Properties.Contains(alias))
            {
                continue;
            }

            object? value = home.GetValue(alias, published: published);
            if (value is not null && !(value is string s && string.IsNullOrWhiteSpace(s)))
            {
                settings.SetValue(alias, value);
            }
        }
    }

    /// <summary>Switches default to "on"; an explicit value on the old Home wins.</summary>
    private static void SetToggles(IContent settings, IContent? home)
    {
        foreach (string alias in Toggles)
        {
            if (!settings.Properties.Contains(alias))
            {
                continue;
            }

            object? existing = home is not null && home.Properties.Contains(alias) ? home.GetValue(alias, published: PublishedContentCompat.IsPublished(home)) : null;
            settings.SetValue(alias, existing ?? 1);
        }
    }

    private async Task<bool> RemoveLegacyHomePropertiesAsync(IContentType homeType)
    {
        if (homeType.Key != SiteBuilderAliases.HomeDocumentTypeKey)
        {
            return true; // Not the package's Home type: never touch it.
        }

        IContentType current = _contentTypes.Get(homeType.Key) ?? homeType;
        string[] present = SiteBuilderAliases.LegacyHomeProperties.Where(a => current.PropertyTypeExists(a)).ToArray();
        if (present.Length == 0)
        {
            return true;
        }

        foreach (string alias in present)
        {
            current.RemovePropertyType(alias);
        }

        foreach (PropertyGroup group in current.PropertyGroups.Where(g => g.PropertyTypes is null || g.PropertyTypes.Count == 0).ToArray())
        {
            current.RemovePropertyGroup(group.Alias);
        }

        Attempt<ContentTypeOperationStatus> update = await _contentTypes.UpdateAsync(current, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!update.Success)
        {
            _logger.LogWarning("Moved settings could not be removed from Home: {Status}", update.Result);
            return false;
        }

        _logger.LogInformation("Removed {Count} settings properties from Home (now on Website Settings)", present.Length);
        return true;
    }

    private void PublishIfNeeded(IContent content, int userId)
    {
        if (PublishedContentCompat.IsPublished(content) && !PublishedContentCompat.HasDraftChanges(content))
        {
            return;
        }

        PublishResult result = _content.Publish(content, ["*"], userId);
        if (!result.Success)
        {
            _logger.LogWarning("{Name} could not be published: {Status}", content.Name, result.Result);
        }
    }

    private IEnumerable<IContent> AllHomes()
    {
        IContentType? homeType = _contentTypes.Get(SiteBuilderAliases.HomeDocumentType);
        if (homeType is null)
        {
            yield break;
        }

        long page = 0;
        long total;
        do
        {
            IEnumerable<IContent> batch = _content.GetPagedOfType(homeType.Id, page, PageSize, out total, null!, Ordering.By("sortOrder")); // no filter: every Home
            foreach (IContent home in batch)
            {
                if (!home.Trashed)
                {
                    yield return home;
                }
            }

            page++;
        }
        while (page * PageSize < total);
    }

    private IEnumerable<IContent> Children(IContent parent)
    {
        long page = 0;
        long total;
        do
        {
            foreach (IContent child in _content.GetPagedChildren(parent.Id, page, PageSize, out total))
            {
                yield return child;
            }

            page++;
        }
        while (page * PageSize < total);
    }

    private static readonly (string Property, string DocumentType, string Noun)[] ScopedPickers =
    [
        (SiteBuilderAliases.Menu, SiteBuilderAliases.MenuDocumentType, "menu"),
        (SiteBuilderAliases.UtilityMenu, SiteBuilderAliases.MenuDocumentType, "menu"),
        (SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType, "header"),
        (SiteBuilderAliases.WebsiteFooter, SiteBuilderAliases.FooterDocumentType, "footer"),
        (SiteBuilderAliases.PageHeader, SiteBuilderAliases.HeaderDocumentType, "header"),
        (SiteBuilderAliases.PageFooter, SiteBuilderAliases.FooterDocumentType, "footer"),
        (SiteBuilderAliases.SiteTheme, SiteBuilderAliases.ThemeDocumentType, "theme"),
        (SiteBuilderAliases.PageTheme, SiteBuilderAliases.ThemeDocumentType, "theme"),
    ];

    public string? PickScopeProblem(IContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        (string Property, string DocumentType, string Noun, Guid Key)[] picks = ScopedPickers
            .Where(p => content.Properties.Contains(p.Property))
            .Select(p => (p.Property, p.DocumentType, p.Noun, Key: ParseKey(content.GetValue<string>(p.Property))))
            .Where(p => p.Key is not null)
            .Select(p => (p.Property, p.DocumentType, p.Noun, p.Key!.Value))
            .ToArray();
        if (picks.Length == 0)
        {
            return null;
        }

        IContent? root = FindSettingsRoot();
        IContent? global = root is null ? null : FindGlobalDefaults(root);
        IContent? owner = SettingsOwner(content);
        foreach ((_, string documentType, string noun, Guid key) in picks)
        {
            if (ById(key) is not { Trashed: false } picked)
            {
                continue; // a deleted pick renders as "not set"; nothing for the editor to fix here
            }

            if (!IsType(picked, documentType))
            {
                return $"\"{picked.Name}\" is not a {noun}. Choose a {noun} from Global Configuration.";
            }

            int? pickedOwner = SettingsLevelId(picked.Path);
            bool shared = global is not null && pickedOwner == global.Id;
            bool sameSite = owner is not null && pickedOwner == owner.Id;
            if (!shared && !sameSite && owner is not null)
            {
                string ownerName = pickedOwner is { } id && _content.GetById(id) is { } other ? other.Name ?? "another website" : "another website";
                return $"The {noun} \"{picked.Name}\" belongs to the settings of \"{ownerName}\". " +
                       $"Choose a {noun} from this website's settings ({owner.Name}) or from Global Defaults.";
            }
        }

        return null;
    }

    /// <summary>
    /// The Site Settings (or Global Defaults) node whose menus, headers and footers <paramref name="content"/>
    /// may use: the settings node itself, the settings node above a Menu/Header/Footer, or the settings of
    /// the website a page belongs to. Null when unknown (nothing is enforced then).
    /// </summary>
    private IContent? SettingsOwner(IContent content)
    {
        string alias = content.ContentType.Alias;
        if (alias is SiteBuilderAliases.SiteSettingsDocumentType or SiteBuilderAliases.GlobalSettingsDocumentType)
        {
            return content;
        }

        IContent? parent = content.ParentId > 0 ? _content.GetById(content.ParentId) : null;
        if (alias is SiteBuilderAliases.MenuDocumentType or SiteBuilderAliases.HeaderDocumentType or SiteBuilderAliases.FooterDocumentType)
        {
            // Directly under the settings node (before 0.23) or inside its Navigation folder.
            return parent is null ? null : SettingsLevelNode(parent);
        }

        // A page: the website is the top-level ancestor; its Website Settings picker names the settings.
        IContent? home = content.Level == 1 || parent is null
            ? content
            : PathIds(parent.Path).Skip(1).FirstOrDefault() is int homeId and > 0 ? _content.GetById(homeId) : null;
        return home is not null && IsType(home, SiteBuilderAliases.HomeDocumentType) ? LinkedSettings(home) : null;
    }

    /// <summary>The level-2 node (a Site Settings or Global Defaults node) at or above <paramref name="node"/>.</summary>
    private IContent? SettingsLevelNode(IContent node) =>
        node.Level <= 2 ? node : SettingsLevelId(node.Path) is int id and > 0 ? _content.GetById(id) : null;

    /// <summary>The id of the level-2 ancestor (a Site Settings or Global Defaults node) in a path.</summary>
    private static int? SettingsLevelId(string? path) => PathIds(path).Skip(2).Select(i => (int?)i).FirstOrDefault();

    private static IEnumerable<int> PathIds(string? path) =>
        (path ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => int.TryParse(p, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int id) ? id : 0);

    /// <summary>
    /// Loads a document by key. <c>IContentService.GetById(Guid)</c> moved to a base interface in
    /// Umbraco 18, so the key is mapped to the id (same API on 17 and 18).
    /// </summary>
    private IContent? ById(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }

    internal static string Udi(Guid key) => "umb://document/" + key.ToString("N");

    internal static Guid? ParseKey(string? value)
    {
        string? first = value?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (first is null)
        {
            return null;
        }

        string raw = first.StartsWith("umb://", StringComparison.OrdinalIgnoreCase) ? first[(first.LastIndexOf('/') + 1)..] : first;
        return Guid.TryParse(raw, out Guid key) ? key : null;
    }

    private static bool IsType(IContent content, string alias) =>
        string.Equals(content.ContentType.Alias, alias, StringComparison.Ordinal);
}
