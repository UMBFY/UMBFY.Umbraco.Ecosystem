using System.Text.Json;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Onboarding;

/// <summary>Reads the Getting Started checklist of the websites (Home nodes at the root).</summary>
public interface IWebsiteSetupStatusService
{
    /// <param name="canSee">Whether the current user may see a website (its Home); used for start nodes.</param>
    /// <param name="cancellationToken">Stops between websites.</param>
    Task<IReadOnlyList<WebsiteSetup>> GetAsync(Func<IContent, bool> canSee, CancellationToken cancellationToken = default);
}

/// <summary>
/// Builds <see cref="WebsiteSetupFacts"/> from content and evaluates them with <see cref="WebsiteSetupGuide"/>.
/// Read-only: it never changes content, and reads the saved (draft) values, which is what the editor sees.
/// </summary>
public sealed class WebsiteSetupStatusService : IWebsiteSetupStatusService
{
    private readonly IContentService _content;
    private readonly IDomainService _domains;
    private readonly IWebsiteSettingsProvisioner _settings;
    private readonly IIdKeyMap _idKeys;

    public WebsiteSetupStatusService(IContentService content, IDomainService domains, IWebsiteSettingsProvisioner settings, IIdKeyMap idKeys)
    {
        _idKeys = idKeys;
        _content = content;
        _domains = domains;
        _settings = settings;
    }

    public async Task<IReadOnlyList<WebsiteSetup>> GetAsync(Func<IContent, bool> canSee, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(canSee);
        List<WebsiteSetup> sites = [];
        IEnumerable<IContent> homes = _content.GetRootContent()
            .Where(c => !c.Trashed && c.ContentType.Alias == SiteBuilderAliases.HomeDocumentType)
            .OrderBy(c => c.SortOrder);
        foreach (IContent home in homes)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!canSee(home))
            {
                continue;
            }

            sites.Add(WebsiteSetupGuide.Evaluate(await ReadAsync(home).ConfigureAwait(false)));
        }

        return sites;
    }

    private async Task<WebsiteSetupFacts> ReadAsync(IContent home)
    {
        IContent? settings = _settings.LinkedSettings(home);
        IContent? header = Picked(settings, SiteBuilderAliases.WebsiteHeader, SiteBuilderAliases.HeaderDocumentType);
        IContent? footer = Picked(settings, SiteBuilderAliases.WebsiteFooter, SiteBuilderAliases.FooterDocumentType);
        IContent? menu = Picked(header, SiteBuilderAliases.Menu, SiteBuilderAliases.MenuDocumentType)
            ?? Picked(settings, SiteBuilderAliases.Menu, SiteBuilderAliases.MenuDocumentType);

        IEnumerable<IDomain> assigned = await _domains.GetAssignedDomainsAsync(home.Key, includeWildcards: false).ConfigureAwait(false);
        bool hasDomain = assigned.Any() || !string.IsNullOrWhiteSpace(Value(settings, SiteBuilderAliases.PrimaryDomain));

        return new WebsiteSetupFacts(
            home.Key,
            home.Name ?? "Website",
            PublishedContentCompat.IsPublished(home),
            PublishedContentCompat.IsPublished(home) && PublishedContentCompat.HasDraftChanges(home),
            CountBlocks(Value(home, SiteBuilderAliases.BlocksProperty)),
            settings?.Key,
            Value(settings, SiteBuilderAliases.SiteName),
            !string.IsNullOrWhiteSpace(Value(settings, SiteBuilderAliases.Logo)),
            !string.IsNullOrWhiteSpace(Value(settings, SiteBuilderAliases.SiteTheme)),
            header?.Key,
            footer?.Key,
            menu?.Key,
            CountBlocks(Value(menu, SiteBuilderAliases.MenuItems)),
            hasDomain,
            CountArray(Value(settings, SiteBuilderAliases.MainNavigation)),
            VisibleChildPages(home));
    }

    /// <summary>
    /// The value of an invariant property, or of the first culture that has one (multilingual websites vary
    /// Home's blocks by language).
    /// </summary>
    internal static string? Value(IContent? content, string alias)
    {
        if (content is null || !content.HasProperty(alias))
        {
            return null;
        }

        if (content.GetValue<string>(alias) is { Length: > 0 } invariant)
        {
            return invariant;
        }

        foreach (string culture in content.AvailableCultures)
        {
            if (content.GetValue<string>(alias, culture) is { Length: > 0 } value)
            {
                return value;
            }
        }

        return null;
    }

    /// <summary>Number of blocks in a Block Grid / Block List value (its <c>contentData</c>); 0 when empty or unreadable.</summary>
    internal static int CountBlocks(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return 0;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("contentData", out JsonElement data)
                && data.ValueKind == JsonValueKind.Array
                ? data.GetArrayLength()
                : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    /// <summary>Number of items in a JSON array value (e.g. Multi URL Picker links); 0 when empty or unreadable.</summary>
    internal static int CountArray(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return 0;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            return doc.RootElement.ValueKind == JsonValueKind.Array ? doc.RootElement.GetArrayLength() : 0;
        }
        catch (JsonException)
        {
            return 0;
        }
    }

    /// <summary>Sub-pages of Home that the automatic menu lists (not in the recycle bin, not hidden from navigation).</summary>
    private int VisibleChildPages(IContent home)
    {
        const int Page = 100;
        return _content.GetPagedChildren(home.Id, 0, Page, out _)
            .Count(c => !c.Trashed && !IsTrue(Value(c, SiteBuilderAliases.HideFromNavigation)));
    }

    private static bool IsTrue(string? value) => value is "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    private IContent? Picked(IContent? owner, string alias, string documentType)
    {
        string? raw = Value(owner, alias)?.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return null;
        }

        Guid? key = UdiParser.TryParse(raw, out Udi? udi) && udi is GuidUdi guidUdi ? guidUdi.Guid
            : Guid.TryParse(raw, out Guid plain) ? plain
            : null;
        if (key is not { } k || _idKeys.GetIdForKey(k, UmbracoObjectTypes.Document) is not { Success: true } id)
        {
            return null;
        }

        return _content.GetById(id.Result) is { Trashed: false } node && node.ContentType.Alias == documentType ? node : null;
    }
}

/// <summary>Which websites a backoffice user sees in Getting Started.</summary>
public static class WebsiteSetupAccess
{
    /// <summary>Administrators see every website; other users the ones inside their content start nodes.</summary>
    public static bool CanSee(bool isAdmin, int[]? startNodes, IContent home)
    {
        if (isAdmin)
        {
            return true;
        }

        if (startNodes is null || startNodes.Length == 0)
        {
            return false;
        }

        if (startNodes.Contains(global::Umbraco.Cms.Core.Constants.System.Root))
        {
            return true;
        }

        HashSet<string> path = [.. home.Path.Split(',', StringSplitOptions.RemoveEmptyEntries)];
        return startNodes.Any(id => path.Contains(id.ToString(System.Globalization.CultureInfo.InvariantCulture)));
    }
}
