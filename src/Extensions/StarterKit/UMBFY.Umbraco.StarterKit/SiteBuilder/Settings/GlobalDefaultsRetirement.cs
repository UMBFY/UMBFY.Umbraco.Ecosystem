using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Services.OperationStatus;
using static UMBFY.Umbraco.StarterKit.SiteBuilder.Settings.HeaderFooterConsolidation;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;

public sealed record GlobalDefaultsRetirementResult(int SitesUpdated, int NodesCopied, bool Removed, IReadOnlyList<string> Messages)
{
    public bool IsComplete => Removed;
}

/// <summary>SK-08.11: every website's own Site Configuration is complete; Global Defaults is removed.</summary>
public interface IGlobalDefaultsRetirement
{
    Task<GlobalDefaultsRetirementResult> RetireAsync(int userId = WebsiteSettingsProvisioner.SystemUserId);
}

/// <summary>
/// Removes Global Defaults without changing what any page shows:
/// <list type="number">
/// <item>Each website's settings get the values they inherited from Global Defaults (a field the website left
/// empty and Global Defaults filled). Switches and domains were never inherited and are left alone. Live and
/// unpublished values are copied separately.</item>
/// <item>Every Global Defaults node a website uses (picked by its settings, by its own headers, footers and menus,
/// or by its pages, e.g. a Header on a page's Layout tab) is copied into the website's Navigation or Designs, and
/// the references point at the copy.</item>
/// <item>Only when every website is done, Global Defaults (with its Navigation and Designs) and its document type
/// are deleted. Until then nothing is deleted and the step runs again on the next start.</item>
/// </list>
/// </summary>
public sealed partial class GlobalDefaultsRetirement : IGlobalDefaultsRetirement
{
    private const int PageSize = 200;

    private static readonly HashSet<string> NeverInherited = new(StringComparer.Ordinal)
    {
        SiteBuilderAliases.PrimaryDomain,
        SiteBuilderAliases.RedirectToPrimaryDomain,
        SiteBuilderAliases.StagingDomains,
    };

    private readonly IContentService _content;
    private readonly IContentTypeService _contentTypes;
    private readonly IWebsiteSettingsProvisioner _settings;
    private readonly ContentVersions _versions;
    private readonly ILogger<GlobalDefaultsRetirement> _logger;

    public GlobalDefaultsRetirement(
        IContentService content,
        IContentTypeService contentTypes,
        IWebsiteSettingsProvisioner settings,
        IIdKeyMap idKeys,
        ILogger<GlobalDefaultsRetirement> logger)
    {
        _content = content;
        _contentTypes = contentTypes;
        _settings = settings;
        _versions = new ContentVersions(content, idKeys);
        _logger = logger;
    }

    public async Task<GlobalDefaultsRetirementResult> RetireAsync(int userId = WebsiteSettingsProvisioner.SystemUserId)
    {
        List<string> messages = [];
        IContent? root = _settings.FindSettingsRoot();
        IContent? global = root is null ? null : FindGlobal(root);
        if (global is null)
        {
            bool typeGone = await DeleteTypeAsync(messages).ConfigureAwait(false);
            return new GlobalDefaultsRetirementResult(0, 0, typeGone, messages);
        }

        IContentType? composition = _contentTypes.Get(SiteBuilderAliases.SiteConfigurationCompositionKey);
        string[] inherited = composition is null
            ? []
            : composition.CompositionPropertyTypes.Concat(composition.PropertyTypes)
                .Where(p => IsInherited(p.Alias, p.PropertyEditorAlias))
                .Select(p => p.Alias)
                .Distinct(StringComparer.Ordinal)
                .ToArray();

        Values? globalLive = PublishedContentCompat.IsPublished(global) ? Read(global, published: true) : null;
        Values globalDraft = Read(global, published: false);
        Dictionary<Guid, IContent> globalNodes = Descendants(global).Where(n => !n.Trashed).ToDictionary(n => n.Key);

        int sites = 0;
        int copied = 0;
        bool failed = false;
        foreach (IContent settings in Children(root!).Where(c => !c.Trashed && c.ContentType.Alias == SiteBuilderAliases.SiteSettingsDocumentType).ToList())
        {
            try
            {
                bool changed = CopyInheritedValues(settings, inherited, globalLive, globalDraft, userId);
                int nodes = CopyGlobalNodes(settings, globalNodes, userId, messages);
                copied += nodes;
                if (changed || nodes > 0)
                {
                    sites++;
                    messages.Add($"'{settings.Name}' now has everything it took from Global Defaults" +
                                 (nodes > 0 ? $" ({nodes} header/footer/menu/theme node(s) copied into its folders)." : "."));
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                failed = true;
                _logger.LogError(ex, "The Global Defaults values of {Settings} could not be copied", settings.Name);
                messages.Add($"'{settings.Name}' could not take over its Global Defaults values: {ex.Message}");
            }
        }

        foreach (IContent home in HomesWithoutSettings())
        {
            failed = true;
            messages.Add($"The website '{home.Name}' has no settings of its own (Home › Configuration); Global Defaults stays until it has.");
        }

        if (failed)
        {
            return new GlobalDefaultsRetirementResult(sites, copied, false, messages);
        }

        _content.Delete(global, userId);
        messages.Add("Global Defaults was removed: every website now has all its settings itself.");
        bool removed = await DeleteTypeAsync(messages).ConfigureAwait(false);
        return new GlobalDefaultsRetirementResult(sites, copied, removed, messages);
    }

    /// <summary>A field the website left empty takes Global Defaults' value (live from live, draft from draft).</summary>
    private bool CopyInheritedValues(IContent settings, IReadOnlyList<string> aliases, Values? globalLive, Values globalDraft, int userId)
    {
        bool live = PublishedContentCompat.IsPublished(settings);
        string[] liveFields = live && globalLive is not null ? Missing(Read(settings, published: true), globalLive, aliases) : [];
        string[] draftFields = Missing(Read(settings, published: false), globalDraft, aliases);
        if (liveFields.Length == 0 && draftFields.Length == 0)
        {
            return false;
        }

        _versions.Update(settings, userId, (content, published) =>
        {
            // The fields were found empty on that version of the website, so they take Global Defaults' value even
            // when the live change has just filled the draft (a draft-only Global value stays an unpublished edit).
            Values source = published && globalLive is not null ? globalLive : globalDraft;
            foreach (string alias in published ? liveFields : draftFields)
            {
                if (content.Properties.Contains(alias))
                {
                    content.SetValue(alias, source[alias]);
                }
            }
        });
        return true;
    }

    /// <summary>
    /// Whether a website took this field from Global Defaults when it left it empty: switches never were (the
    /// website's own switch applies), and neither were domains.
    /// </summary>
    internal static bool IsInherited(string alias, string editorAlias) =>
        !NeverInherited.Contains(alias) && editorAlias != Constants.PropertyEditors.Aliases.Boolean;

    internal static string[] Missing(Values own, Values global, IReadOnlyList<string> aliases) =>
        aliases.Where(a => !HasValue(own[a]) && HasValue(global[a])).ToArray();

    /// <summary>
    /// Copies the Global Defaults nodes this website uses into its own folders (following references from copied
    /// nodes too, e.g. a header's menu) and points every reference at the copy.
    /// </summary>
    private int CopyGlobalNodes(IContent settings, IReadOnlyDictionary<Guid, IContent> globalNodes, int userId, List<string> messages)
    {
        if (globalNodes.Count == 0)
        {
            return 0;
        }

        List<IContent> scope = [_versions.ById(settings.Key) ?? settings, .. Descendants(settings).Where(n => !n.Trashed)];
        foreach (IContent home in _settings.SitesUsing(settings))
        {
            scope.Add(home);
            scope.AddRange(Descendants(home).Where(n => !n.Trashed));
        }

        Dictionary<Guid, Guid> copies = [];
        Queue<Guid> pending = new(scope.SelectMany(ReferencedKeys).Where(globalNodes.ContainsKey).Distinct());
        SettingsFolders? folders = null;
        while (pending.TryDequeue(out Guid key))
        {
            if (copies.ContainsKey(key) || !globalNodes.TryGetValue(key, out IContent? original) || IsFolder(original))
            {
                continue;
            }

            folders ??= _settings.EnsureFolders(_versions.ById(settings.Key) ?? settings, userId, publish: PublishedContentCompat.IsPublished(settings));
            IContent target = original.ContentType.Alias == SiteBuilderAliases.ThemeDocumentType ? folders.Designs : folders.Navigation;
            IContent copy = _content.Copy(original, target.Id, relateToOriginal: false, recursive: false, userId)
                ?? throw new InvalidOperationException($"'{original.Name}' could not be copied.");
            if (PublishedContentCompat.IsPublished(original))
            {
                _versions.Publish(copy, userId);
            }

            copies[key] = copy.Key;
            scope.Add(_versions.ById(copy.Key) ?? copy);
            foreach (Guid next in ReferencedKeys(original).Where(globalNodes.ContainsKey))
            {
                pending.Enqueue(next);
            }

            messages.Add($"'{settings.Name}': copied '{original.Name}' from Global Defaults into its {target.Name}.");
        }

        if (copies.Count == 0)
        {
            return 0;
        }

        foreach (IContent node in scope)
        {
            IContent current = _versions.ById(node.Key) ?? node;
            if (ReferencedKeys(current).Any(copies.ContainsKey))
            {
                _versions.Update(current, userId, (content, _) => Rewrite(content, copies));
            }
        }

        return copies.Count;
    }

    /// <summary>Document keys mentioned in any version's values (pickers store UDIs; blocks may store either form).</summary>
    private static IEnumerable<Guid> ReferencedKeys(IContent content)
    {
        foreach (IProperty property in content.Properties)
        {
            foreach (object? value in new[] { content.GetValue(property.Alias), content.GetValue(property.Alias, published: true) })
            {
                foreach (Guid key in KeysIn(value as string))
                {
                    yield return key;
                }
            }
        }
    }

    /// <summary>Document keys in a stored value, in either form ("N" in UDIs, "D" in some block data).</summary>
    internal static IEnumerable<Guid> KeysIn(string? text)
    {
        if (text is null || text.Length < 32)
        {
            yield break;
        }

        foreach (Match match in KeyPattern().Matches(text))
        {
            if (Guid.TryParse(match.Value, out Guid key))
            {
                yield return key;
            }
        }
    }

    private static void Rewrite(IContent content, IReadOnlyDictionary<Guid, Guid> copies)
    {
        foreach (IProperty property in content.Properties)
        {
            if (content.GetValue(property.Alias) is not string text || text.Length < 32)
            {
                continue;
            }

            string updated = Rewrite(text, copies);
            if (!string.Equals(updated, text, StringComparison.Ordinal))
            {
                content.SetValue(property.Alias, updated);
            }
        }
    }

    /// <summary>Points every reference (either key form, any case) at the copy.</summary>
    internal static string Rewrite(string text, IReadOnlyDictionary<Guid, Guid> copies)
    {
        string updated = text;
        foreach ((Guid from, Guid to) in copies)
        {
            updated = Regex.Replace(updated, Regex.Escape(from.ToString("N")), to.ToString("N"), RegexOptions.IgnoreCase);
            updated = Regex.Replace(updated, Regex.Escape(from.ToString("D")), to.ToString("D"), RegexOptions.IgnoreCase);
        }

        return updated;
    }

    private async Task<bool> DeleteTypeAsync(List<string> messages)
    {
        if (_contentTypes.Get(SiteBuilderAliases.GlobalSettingsDocumentTypeKey) is not { } type)
        {
            return true;
        }

        if (_content.Count(type.Alias) > 0)
        {
            messages.Add("The Global Defaults document type stays while a node of that type exists.");
            return false;
        }

        ContentTypeOperationStatus status = await _contentTypes.DeleteAsync(type.Key, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (status != ContentTypeOperationStatus.Success)
        {
            messages.Add($"The Global Defaults document type could not be removed ({status}); retried on the next start.");
            return false;
        }

        messages.Add("The Global Defaults document type was removed.");
        return true;
    }

    private IContent? FindGlobal(IContent root) =>
        _versions.ById(SiteBuilderAliases.GlobalDefaultsContentKey) is { Trashed: false } known &&
        known.ContentType.Alias == SiteBuilderAliases.GlobalSettingsDocumentType
            ? known
            : Children(root).FirstOrDefault(c => !c.Trashed && c.ContentType.Alias == SiteBuilderAliases.GlobalSettingsDocumentType);

    private IEnumerable<IContent> HomesWithoutSettings()
    {
        if (_contentTypes.Get(SiteBuilderAliases.HomeDocumentType) is not { } homeType)
        {
            yield break;
        }

        long page = 0;
        long total;
        do
        {
            foreach (IContent home in _content.GetPagedOfType(homeType.Id, page, PageSize, out total, null!, Ordering.By("sortOrder")))
            {
                if (!home.Trashed && _settings.LinkedSettings(home) is null)
                {
                    yield return home;
                }
            }

            page++;
        }
        while (page * PageSize < total);
    }

    private static bool IsFolder(IContent content) =>
        content.ContentType.Alias is SiteBuilderAliases.NavigationFolderDocumentType or SiteBuilderAliases.DesignsFolderDocumentType;

    private static Values Read(IContent content, bool published) =>
        new(content.Properties.ToDictionary(p => p.Alias, p => content.GetValue(p.Alias, published: published), StringComparer.Ordinal));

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

    private IEnumerable<IContent> Descendants(IContent parent)
    {
        long page = 0;
        long total;
        do
        {
            foreach (IContent child in _content.GetPagedDescendants(parent.Id, page, PageSize, out total))
            {
                yield return child;
            }

            page++;
        }
        while (page * PageSize < total);
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{4}-?[0-9a-fA-F]{12}")]
    private static partial Regex KeyPattern();
}
