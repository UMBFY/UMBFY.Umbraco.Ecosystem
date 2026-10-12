using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using static UMBFY.Umbraco.StarterKit.SiteBuilder.Settings.HeaderFooterConsolidation;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

public sealed record HeaderFooterConsolidationResult(int NodesCreated, int SettingsUpdated, bool FieldsRemoved, IReadOnlyList<string> Messages)
{
    public bool IsComplete => FieldsRemoved;
}

/// <summary>SK-08.10: moves every website's header and footer from its settings into Header and Footer nodes.</summary>
public interface IHeaderFooterConsolidator
{
    Task<HeaderFooterConsolidationResult> ConsolidateAsync(int userId = WebsiteSettingsProvisioner.SystemUserId);
}

/// <summary>
/// For Global Defaults and each website (in that order):
/// <list type="number">
/// <item>Header and footer: when the settings show their own header (no Website Header picked), a "Website header"
/// node is created in the settings' Navigation folder with the values that render today (the website's, else
/// Global Defaults'), and Website Header is set. Same for the footer.</item>
/// <item>Menu Design moves onto the Menu the website header uses (a Menu without entries is the automatic menu).</item>
/// </list>
/// Live and unpublished values are moved separately: the live version only gets what was live, unpublished
/// edits stay unpublished. When everything is moved, the fields are removed from the settings types; until then
/// pages keep rendering from the settings and the step runs again on the next start.
/// </summary>
public sealed class HeaderFooterConsolidator : IHeaderFooterConsolidator
{
    private const string MenuNodeName = "Main menu";

    private readonly IContentService _content;
    private readonly IContentTypeService _contentTypes;
    private readonly IWebsiteSettingsProvisioner _settings;
    private readonly IIdKeyMap _idKeys;
    private readonly ILogger<HeaderFooterConsolidator> _logger;

    public HeaderFooterConsolidator(
        IContentService content,
        IContentTypeService contentTypes,
        IWebsiteSettingsProvisioner settings,
        IIdKeyMap idKeys,
        ILogger<HeaderFooterConsolidator> logger)
    {
        _idKeys = idKeys;
        _content = content;
        _contentTypes = contentTypes;
        _settings = settings;
        _logger = logger;
    }

    public async Task<HeaderFooterConsolidationResult> ConsolidateAsync(int userId = WebsiteSettingsProvisioner.SystemUserId)
    {
        List<string> messages = [];
        IContentType? composition = _contentTypes.Get(SiteBuilderAliases.SiteConfigurationCompositionKey);
        if (composition is null || _contentTypes.Get(SiteBuilderAliases.HeaderDocumentType) is null ||
            _contentTypes.Get(SiteBuilderAliases.FooterDocumentType) is null)
        {
            return new HeaderFooterConsolidationResult(0, 0, false, ["The Header and Footer types are not installed yet."]);
        }

        if (!RemovedFromSettings.Where(a => a != SiteBuilderAliases.MainNavigation).Any(composition.PropertyTypeExists))
        {
            return new HeaderFooterConsolidationResult(0, 0, true, messages);
        }

        int created = 0;
        int updated = 0;
        bool failed = false;
        IContent root = _settings.EnsureSettingsRoot(userId);
        IContent? global = _settings.FindGlobalDefaults(root);
        List<IContent> owners = [.. global is null ? [] : new[] { global }];
        owners.AddRange(Children(root).Where(c => !c.Trashed && c.ContentType.Alias == SiteBuilderAliases.SiteSettingsDocumentType));

        // Global Defaults as they were before this step: websites inherit what rendered, not Global's new picker.
        GlobalSnapshot? before = global is null
            ? null
            : new GlobalSnapshot(
                global,
                PublishedContentCompat.IsPublished(global) ? Read(global, published: true) : null,
                Read(global, published: false),
                PickedNode(global, SiteBuilderAliases.Menu, SiteBuilderAliases.MenuDocumentType));

        foreach (IContent owner in owners)
        {
            try
            {
                (int nodes, bool changed) = Consolidate(owner, global is not null && owner.Id == global.Id ? null : before, userId, messages);
                created += nodes;
                updated += changed ? 1 : 0;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                failed = true;
                _logger.LogError(ex, "The header and footer of {Settings} could not be moved into nodes", owner.Name);
                messages.Add($"The header and footer of '{owner.Name}' could not be moved: {ex.Message}");
            }
        }

        // Simple Menu Links has no node to move to; it stays while a website still uses it.
        bool linksInUse = owners.Any(o => o.Properties.Contains(SiteBuilderAliases.MainNavigation) &&
            (HasValue(o.GetValue(SiteBuilderAliases.MainNavigation)) || HasValue(o.GetValue(SiteBuilderAliases.MainNavigation, published: true))));
        if (linksInUse)
        {
            messages.Add("Simple Menu Links stays on the settings while a website uses it; replace it with a Menu to remove it.");
        }

        bool removed = !failed && await RemoveSettingsFieldsAsync(messages, keep: linksInUse ? SiteBuilderAliases.MainNavigation : null).ConfigureAwait(false);
        if (created > 0)
        {
            messages.Add($"Headers and footers moved into Navigation: {created} node(s) created, {updated} settings updated.");
        }

        return new HeaderFooterConsolidationResult(created, updated, removed, messages);
    }

    private sealed record GlobalSnapshot(IContent Node, Values? Live, Values Draft, IContent? Menu);

    private (int Nodes, bool Changed) Consolidate(IContent owner, GlobalSnapshot? global, int userId, List<string> messages)
    {
        bool live = PublishedContentCompat.IsPublished(owner);
        Values? ownLive = live ? Read(owner, published: true) : null;
        Values ownDraft = Read(owner, published: false);
        Values? globalLive = global?.Live;
        Values? globalDraft = global?.Draft;

        int nodes = 0;
        Dictionary<string, Guid?> livePicks = new(StringComparer.Ordinal);
        Dictionary<string, Guid?> draftPicks = new(StringComparer.Ordinal);
        SettingsFolders? folders = null;
        foreach (Kind kind in new[] { HeaderFooterConsolidation.Header, HeaderFooterConsolidation.Footer })
        {
            IReadOnlyDictionary<string, object?>? livePlan = ownLive is null
                ? null
                : Plan(kind, ownLive, global is null ? null : globalLive ?? Empty, Resolves(kind, EffectivePicker(kind, ownLive, global is null ? null : globalLive), live: true));
            IReadOnlyDictionary<string, object?>? draftPlan =
                Plan(kind, ownDraft, global is null ? null : globalDraft ?? Empty, Resolves(kind, EffectivePicker(kind, ownDraft, global is null ? null : globalDraft), live: false));
            if (livePlan is null && draftPlan is null)
            {
                continue;
            }

            folders ??= _settings.EnsureFolders(owner, userId, publish: live);
            IContent node = CreateNode(folders.Navigation, kind.DocumentType, kind.NodeName, livePlan, draftPlan, userId);
            nodes++;
            livePicks[kind.Picker] = livePlan is null ? null : node.Key;
            draftPicks[kind.Picker] = draftPlan is null ? null : node.Key;
            messages.Add($"'{owner.Name}': its {kind.Name} is now the node '{kind.NodeName}' (Navigation).");
        }

        if (livePicks.Count > 0)
        {
            Update(owner, userId, (content, published) =>
            {
                foreach ((string picker, Guid? key) in published ? livePicks : draftPicks)
                {
                    if (key is { } k)
                    {
                        content.SetValue(picker, WebsiteSettingsProvisioner.Udi(k));
                    }
                }
            });
        }

        nodes += MoveMenu(owner, global, userId, messages, ref folders);
        return (nodes, livePicks.Count > 0);
    }

    /// <summary>
    /// The website's Menu Design goes onto the Menu its website header uses, unless that Menu has its own (which
    /// already wins). With an automatic menu, a Menu without entries (still automatic) is created for the design.
    /// </summary>
    private int MoveMenu(IContent owner, GlobalSnapshot? global, int userId, List<string> messages, ref SettingsFolders? folders)
    {
        IContent current = ById(owner.Key) ?? owner;

        // The website's own header (created above, or the one it already picked).
        IContent? header = PickedNode(current, SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType);
        if (header is null || !IsInside(header, current))
        {
            return 0; // a header shared with other websites (or Global Defaults'): nothing of this website's to move
        }

        // A picked header without a Menu used the settings' Menu; that field goes, so the header gets it.
        IContent? menu = PickedNode(header, SiteBuilderAliases.Menu, SiteBuilderAliases.MenuDocumentType);
        if (menu is null && (PickedNode(current, SiteBuilderAliases.Menu, SiteBuilderAliases.MenuDocumentType) ?? global?.Menu) is { } fallback)
        {
            Guid fallbackKey = fallback.Key;
            Update(header, userId, (content, _) =>
            {
                if (!HasValue(content.GetValue(SiteBuilderAliases.Menu)))
                {
                    content.SetValue(SiteBuilderAliases.Menu, WebsiteSettingsProvisioner.Udi(fallbackKey));
                }
            });
            messages.Add($"'{owner.Name}': the header '{header.Name}' now names the menu '{fallback.Name}' it was using.");
            menu = fallback;
        }

        object? design = EffectiveMenuDesign(Read(current, published: false), global?.Draft);
        if (design is null || (global is not null && !HasValue(current.GetValue(SiteBuilderAliases.MenuDesign))))
        {
            return 0; // no design of its own: the menu keeps following Global Defaults
        }
        if (menu is not null)
        {
            if (HasValue(menu.GetValue(SiteBuilderAliases.MenuDesign)))
            {
                return 0; // the Menu's own design already wins
            }

            int copies = 0;
            if (!IsInside(menu, current))
            {
                // A menu shared with other websites (Global Defaults): this website gets its own copy to style.
                folders ??= _settings.EnsureFolders(current, userId, publish: PublishedContentCompat.IsPublished(current));
                bool menuLive = PublishedContentCompat.IsPublished(menu);
                IContent copy = _content.Copy(menu, folders.Navigation.Id, relateToOriginal: false, userId)
                    ?? throw new InvalidOperationException($"The menu '{menu.Name}' could not be copied.");
                if (menuLive)
                {
                    Publish(copy, userId);
                }

                IContent shared = menu;
                menu = ById(copy.Key) ?? copy;
                Guid copyKey = menu.Key;
                Update(header, userId, (content, _) => content.SetValue(SiteBuilderAliases.Menu, WebsiteSettingsProvisioner.Udi(copyKey)));
                messages.Add($"'{owner.Name}': the shared menu '{shared.Name}' was copied into its Navigation to keep its own Menu Design.");
                copies = 1;
            }

            Update(menu, userId, (content, _) => content.SetValue(SiteBuilderAliases.MenuDesign, design));
            messages.Add($"'{owner.Name}': its Menu Design is now on the menu '{menu.Name}'.");
            return copies;
        }

        folders ??= _settings.EnsureFolders(current, userId, publish: PublishedContentCompat.IsPublished(current));
        Dictionary<string, object?> values = new(StringComparer.Ordinal) { [SiteBuilderAliases.MenuDesign] = design };
        IContent created = CreateNode(folders.Navigation, SiteBuilderAliases.MenuDocumentType, MenuNodeName,
            PublishedContentCompat.IsPublished(current) ? values : null, values, userId);
        Update(header, userId, (content, _) =>
        {
            if (!HasValue(content.GetValue(SiteBuilderAliases.Menu)))
            {
                content.SetValue(SiteBuilderAliases.Menu, WebsiteSettingsProvisioner.Udi(created.Key));
            }
        });
        messages.Add($"'{owner.Name}': its Menu Design is now on the menu '{MenuNodeName}' (automatic: it lists your pages).");
        return 1;
    }

    private IContent CreateNode(
        IContent folder,
        string documentType,
        string name,
        IReadOnlyDictionary<string, object?>? live,
        IReadOnlyDictionary<string, object?>? draft,
        int userId)
    {
        IContent node = _content.Create(name, folder.Id, documentType, userId);
        Apply(node, live ?? draft!);
        _content.Save(node, userId);
        if (live is not null && PublishedContentCompat.IsPublished(_content.GetById(folder.Id) ?? folder))
        {
            PublishResult published = _content.Publish(node, ["*"], userId);
            if (!published.Success)
            {
                throw new InvalidOperationException($"'{name}' could not be published ({published.Result}).");
            }

            if (draft is not null && !SameValues(live, draft))
            {
                IContent latest = ById(node.Key) ?? node;
                Apply(latest, draft);
                _content.Save(latest, userId);
            }
        }

        return ById(node.Key) ?? node;
    }

    private static void Apply(IContent node, IReadOnlyDictionary<string, object?> values)
    {
        foreach (IProperty property in node.Properties)
        {
            if (values.TryGetValue(property.Alias, out object? value))
            {
                node.SetValue(property.Alias, value);
            }
            else if (property.Alias != SiteBuilderAliases.MenuItems)
            {
                node.SetValue(property.Alias, null);
            }
        }
    }

    /// <summary>
    /// Changes the live version and the unpublished draft separately. A node with unpublished edits is published
    /// from its live values plus the change, then its edits are put back on top (still unpublished).
    /// </summary>
    private void Update(IContent node, int userId, Action<IContent, bool> change)
    {
        IContent content = ById(node.Key) ?? node;
        if (!PublishedContentCompat.IsPublished(content))
        {
            change(content, false);
            _content.Save(content, userId);
            return;
        }

        if (!PublishedContentCompat.HasDraftChanges(content))
        {
            change(content, true);
            _content.Save(content, userId);
            Publish(content, userId);
            return;
        }

        string? draftName = content.Name;
        Dictionary<string, object?> draft = content.Properties.ToDictionary(p => p.Alias, p => content.GetValue(p.Alias), StringComparer.Ordinal);
        foreach (IProperty property in content.Properties)
        {
            content.SetValue(property.Alias, content.GetValue(property.Alias, published: true));
        }

        content.Name = PublishedContentCompat.PublishName(content) ?? draftName;
        change(content, true);
        _content.Save(content, userId);
        Publish(content, userId);

        IContent latest = ById(content.Key) ?? content;
        foreach ((string alias, object? value) in draft)
        {
            latest.SetValue(alias, value);
        }

        latest.Name = draftName;
        change(latest, false);
        _content.Save(latest, userId);
    }

    private void Publish(IContent content, int userId)
    {
        PublishResult result = _content.Publish(content, ["*"], userId);
        if (!result.Success)
        {
            throw new InvalidOperationException($"'{content.Name}' could not be published ({result.Result}).");
        }
    }

    private async Task<bool> RemoveSettingsFieldsAsync(List<string> messages, string? keep)
    {
        IContentType? composition = _contentTypes.Get(SiteBuilderAliases.SiteConfigurationCompositionKey);
        if (composition is null)
        {
            return false;
        }

        string[] present = RemovedFromSettings.Where(a => a != keep && composition.PropertyTypeExists(a)).ToArray();
        if (present.Length == 0)
        {
            return true;
        }

        foreach (string alias in present)
        {
            composition.RemovePropertyType(alias);
        }

        Describe(composition, SiteBuilderAliases.WebsiteHeader, HeaderFooterTexts.WebsiteHeader);
        Describe(composition, SiteBuilderAliases.WebsiteFooter, HeaderFooterTexts.WebsiteFooter);

        Attempt<ContentTypeOperationStatus> update = await _contentTypes.UpdateAsync(composition, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!update.Success)
        {
            messages.Add($"The old header and footer fields could not be removed from the settings ({update.Result}); retried on the next start.");
            return false;
        }

        messages.Add($"Header and footer fields removed from Site Settings and Global Defaults ({present.Length}); only Website Header and Website Footer stay.");
        await DescribeTypeAsync(SiteBuilderAliases.HeaderDocumentType, HeaderFooterTexts.HeaderType, SiteBuilderAliases.Menu, HeaderFooterTexts.MenuPicker).ConfigureAwait(false);
        await DescribeTypeAsync(SiteBuilderAliases.FooterDocumentType, HeaderFooterTexts.FooterType, null, null).ConfigureAwait(false);
        await DescribeTypeAsync(SiteBuilderAliases.MenuDocumentType, HeaderFooterTexts.MenuType, SiteBuilderAliases.MenuDesign, HeaderFooterTexts.MenuDesign).ConfigureAwait(false);
        return true;
    }

    private static void Describe(IContentType type, string alias, string description)
    {
        if (type.PropertyTypes.FirstOrDefault(p => p.Alias == alias) is { } property)
        {
            property.Description = description;
        }
    }

    /// <summary>The help texts of the Header, Footer and Menu types follow the new model (names an agency changed stay).</summary>
    private async Task DescribeTypeAsync(string alias, string description, string? property, string? propertyDescription)
    {
        if (_contentTypes.Get(alias) is not { } type)
        {
            return;
        }

        type.Description = description;
        if (property is not null && propertyDescription is not null)
        {
            Describe(type, property, propertyDescription);
        }

        Attempt<ContentTypeOperationStatus> update = await _contentTypes.UpdateAsync(type, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!update.Success)
        {
            _logger.LogInformation("The description of {Type} was not updated: {Status}", alias, update.Result);
        }
    }

    private bool Resolves(Kind kind, object? picker, bool live)
    {
        if (WebsiteSettingsProvisioner.ParseKey(picker as string) is not { } key || ById(key) is not { Trashed: false } node)
        {
            return false;
        }

        return node.ContentType.Alias == kind.DocumentType && (!live || PublishedContentCompat.IsPublished(node));
    }

    private IContent? PickedNode(IContent content, string alias, string documentType) =>
        content.Properties.Contains(alias) &&
        WebsiteSettingsProvisioner.ParseKey(content.GetValue<string>(alias)) is { } key &&
        ById(key) is { Trashed: false } node && node.ContentType.Alias == documentType
            ? node
            : null;

    private IContent? ById(Guid key)
    {
        Attempt<int> id = _idKeys.GetIdForKey(key, UmbracoObjectTypes.Document);
        return id.Success ? _content.GetById(id.Result) : null;
    }

    private static bool IsInside(IContent node, IContent owner) =>
        node.Path.Split(',').Contains(owner.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));

    private static Values Read(IContent content, bool published) =>
        new(content.Properties.ToDictionary(p => p.Alias, p => content.GetValue(p.Alias, published: published), StringComparer.Ordinal));

    private static readonly Values Empty = new(new Dictionary<string, object?>());

    private static bool SameValues(IReadOnlyDictionary<string, object?> a, IReadOnlyDictionary<string, object?> b) =>
        a.Count == b.Count && a.All(p => b.TryGetValue(p.Key, out object? v) && Equals(Normalize(p.Value), Normalize(v)));

    private static object? Normalize(object? value) => value is string s ? s.Trim() : value;

    private IEnumerable<IContent> Children(IContent parent)
    {
        const int pageSize = 200;
        long page = 0;
        long total;
        do
        {
            foreach (IContent child in _content.GetPagedChildren(parent.Id, page, pageSize, out total))
            {
                yield return child;
            }

            page++;
        }
        while (page * pageSize < total);
    }
}
