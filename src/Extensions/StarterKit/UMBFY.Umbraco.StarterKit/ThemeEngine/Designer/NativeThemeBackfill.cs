using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;

public interface INativeThemeBackfill
{
    NativeThemeBackfillResult Run();
}

/// <param name="ThemesUpdated">Theme nodes that gained at least one native value.</param>
/// <param name="Messages">What to show the person running the upgrade.</param>
public sealed record NativeThemeBackfillResult(int ThemesUpdated, IReadOnlyList<string> Messages);

/// <summary>
/// ADR-0020: fills the Theme node's native properties from the recipe already stored in <c>design</c>, once per
/// theme, so an upgraded site keeps the design it had and the native tabs open on the right values.
/// <para>
/// Additive and idempotent (ADR-0011): a native property is written only when it is empty and the recipe has a
/// value for it. Running it twice changes nothing, and an editor's later change is never overwritten. A theme
/// published with no draft changes is republished, so an upgrade does not leave every theme showing as edited.
/// </para>
/// </summary>
public sealed class NativeThemeBackfill : INativeThemeBackfill
{
    private const int PageSize = 100;

    private readonly IContentService _content;
    private readonly IContentTypeService _contentTypes;
    private readonly ILogger<NativeThemeBackfill> _logger;

    public NativeThemeBackfill(
        IContentService content,
        IContentTypeService contentTypes,
        ILogger<NativeThemeBackfill> logger)
    {
        _content = content;
        _contentTypes = contentTypes;
        _logger = logger;
    }

    public NativeThemeBackfillResult Run()
    {
        List<string> messages = [];
        if (_contentTypes.Get(SiteBuilderAliases.ThemeDocumentTypeKey) is not { } themeType)
        {
            return new NativeThemeBackfillResult(0, messages);
        }

        // Nothing to fill until the native properties are installed.
        if (!themeType.PropertyTypes.Any(p => NativeThemeProperties.Aliases.Contains(p.Alias)))
        {
            return new NativeThemeBackfillResult(0, messages);
        }

        int updated = 0;
        foreach (IContent theme in ThemesOfType(themeType.Id))
        {
            try
            {
                if (Backfill(theme))
                {
                    updated++;
                }
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogWarning(ex, "Could not fill the theme tabs of {Key}", theme.Key);
                messages.Add($"The design tabs of \"{theme.Name}\" could not be filled in: {ex.Message}");
            }
        }

        if (updated > 0)
        {
            messages.Add($"Design tabs filled in from the stored design on {updated} theme(s).");
        }

        return new NativeThemeBackfillResult(updated, messages);
    }

    private IEnumerable<IContent> ThemesOfType(int contentTypeId)
    {
        long page = 0;
        long total;
        do
        {
            // No filter: every theme node. Matches WebsiteSettingsProvisioner's paging over Home nodes.
            IEnumerable<IContent> batch =
                _content.GetPagedOfType(contentTypeId, page++, PageSize, out total, null!, Ordering.By("sortOrder"));
            foreach (IContent theme in batch)
            {
                yield return theme;
            }
        }
        while (page * PageSize < total);
    }

    /// <summary>
    /// The backfill's whole decision, as a pure function so it can be tested without Umbraco services: for each
    /// alias the recipe has a value for, write it only when the theme declares that property and holds nothing in
    /// it. Running the plan twice therefore yields no writes the second time, and an editor's value always wins.
    /// </summary>
    internal static IReadOnlyDictionary<string, string?> Plan(
        ThemeRecipe recipe,
        Func<string, string?> current,
        Func<string, bool> declares)
    {
        Dictionary<string, string?> writes = [];
        foreach ((string alias, string? value) in ThemeRecipeProjection.Flatten(recipe))
        {
            if (value is null || !declares(alias) || !string.IsNullOrWhiteSpace(current(alias)))
            {
                continue;
            }

            writes[alias] = value;
        }

        // The named style registries are collections, not scalars, so Flatten does not carry them. Without this
        // an upgraded theme keeps its styles in `design` while the new collection sits empty, and because the
        // scalars above make the node count as migrated, the next save reads that empty collection as "the
        // editor deleted every style" and the registry is lost (V1 issue #432). Writing the registry into the
        // collection is what makes an empty collection mean a deletion.
        AddCollection(
            writes,
            SiteBuilderAliases.ThemeSectionStyles,
            current,
            declares,
            () => NativeStyleCollections.Sections(recipe.Sections));

        AddCollection(
            writes,
            SiteBuilderAliases.ThemeButtonStyles,
            current,
            declares,
            () => NativeStyleCollections.Buttons(recipe.Buttons));

        AddCollection(
            writes,
            SiteBuilderAliases.ThemeFonts,
            current,
            declares,
            () => NativeStyleCollections.Fonts(recipe.Fonts));

        AddCollection(
            writes,
            SiteBuilderAliases.ThemeTypography,
            current,
            declares,
            () => NativeStyleCollections.Typography(recipe.Type));

        return writes;
    }

    private static void AddCollection(
        Dictionary<string, string?> writes,
        string alias,
        Func<string, string?> current,
        Func<string, bool> declares,
        Func<string?> build)
    {
        if (!declares(alias) || !string.IsNullOrWhiteSpace(current(alias)))
        {
            return;
        }

        if (build() is { } json)
        {
            writes[alias] = json;
        }
    }

    private bool Backfill(IContent theme)
    {
        if (ThemeRecipe.Parse(theme.GetValue<string>(SiteBuilderAliases.ThemeDesign)) is not { } recipe)
        {
            // No stored design: the native defaults already describe this theme.
            return false;
        }

        // Read before changing anything: SetValue marks the node as edited.
        bool republish = PublishedContentCompat.IsPublished(theme) && !PublishedContentCompat.HasDraftChanges(theme);

        IReadOnlyDictionary<string, string?> writes = Plan(
            recipe,
            alias => theme.HasProperty(alias) ? theme.GetValue(alias)?.ToString() : null,
            theme.HasProperty);

        if (writes.Count == 0)
        {
            return false;
        }

        foreach ((string alias, string? value) in writes)
        {
            theme.SetValue(alias, value);
        }

        _content.Save(theme, WebsiteSettingsProvisioner.SystemUserId);
        if (republish)
        {
            PublishResult result = _content.Publish(theme, ["*"], WebsiteSettingsProvisioner.SystemUserId);
            if (!result.Success)
            {
                _logger.LogWarning(
                    "The design tabs of {Key} were saved but not published: {Status}",
                    theme.Key,
                    result.Result);
            }
        }

        return true;
    }
}
