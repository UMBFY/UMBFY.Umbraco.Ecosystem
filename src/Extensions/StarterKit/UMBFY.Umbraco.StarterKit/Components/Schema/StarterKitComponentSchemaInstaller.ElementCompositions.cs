using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Exceptions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Shared Block Grid element compositions (heading, actions, section chrome) and full-width
/// property appearance upgrades for visual editors.
/// </summary>
public sealed partial class StarterKitComponentSchemaInstaller
{
    /// <summary>Property aliases that should render label-on-top (full editor width).</summary>
    private static readonly HashSet<string> FullWidthPropertyAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        "heading",
        "description",
        "body",
        "buttons",
        "mediaSource",
        "variant",
        "background",
        "sectionStyle",
        "alignment",
        "spacing",
        "gap",
        "typography",
        "responsive",
        "design",
        "appearance",
        "outroHeading",
        "outroDescription",
        "outroButtons",
    };

    internal static readonly Guid[] HeadingCompositionTargets =
    [
        ComponentSchemaAliases.HeroContentKey,
        ComponentSchemaAliases.TextSectionContentKey,
        ComponentSchemaAliases.FeatureGridContentKey,
        ComponentSchemaAliases.CardGridContentKey,
        ComponentSchemaAliases.ContentMediaContentKey,
        ComponentSchemaAliases.CtaBannerContentKey,
        ComponentSchemaAliases.FaqContentKey,
        ComponentSchemaAliases.TestimonialsContentKey,
        ComponentSchemaAliases.StatisticsContentKey,
        ComponentSchemaAliases.LogoCloudContentKey,
        ComponentSchemaAliases.PricingContentKey,
        ComponentSchemaAliases.ImageGalleryContentKey,
        ComponentSchemaAliases.InstagramFeedContentKey,
        ComponentSchemaAliases.IconListContentKey,
        ComponentSchemaAliases.RelatedContentKey,
        ComponentSchemaAliases.VideoEmbedContentKey,
        ComponentSchemaAliases.TabsContentKey,
        ComponentSchemaAliases.TeamContentKey,
        ComponentSchemaAliases.ProcessContentKey,
        ComponentSchemaAliases.CountdownContentKey,
        ComponentSchemaAliases.ScheduleContentKey,
        ComponentSchemaAliases.CaseStudyContentKey,
        ComponentSchemaAliases.MapContentKey,
        ComponentSchemaAliases.EmbedContentKey,
        ComponentSchemaAliases.HtmlEmbedContentKey,
        ComponentSchemaAliases.SiteMapContentKey,
        ComponentSchemaAliases.CodeContentKey,
    ];

    private static readonly Guid[] ActionsCompositionTargets =
    [
        ComponentSchemaAliases.HeroContentKey,
        ComponentSchemaAliases.TextSectionContentKey,
        ComponentSchemaAliases.FeatureGridContentKey,
        ComponentSchemaAliases.CardGridContentKey,
        ComponentSchemaAliases.ContentMediaContentKey,
        ComponentSchemaAliases.CtaBannerContentKey,
        ComponentSchemaAliases.PricingContentKey,
    ];

    /// <summary>
    /// 0.104 (#435): blocks that can carry a closing block. A section with a body worth closing (items, plans,
    /// questions, a story) gets the Outro composition; the Hero opens a page and never closes one, and the
    /// single-purpose embeds (Map, Embed, HTML, Site Map, Code, Countdown, Video) keep their own minimal Content tab.
    /// Text Section renders through its own markup renderer and joined under #436. The Hero stays out: its heading
    /// is the block's content rather than an intro above a body, so hiding it would blank the block, and a hero that
    /// opens a page has nothing to close.
    /// </summary>
    /// <summary>
    /// 0.104 (#435): item types that carry a link and whose rendered link honours an accessible label. The team's
    /// social links build their own label from the member's name, and the header, footer and gallery items render
    /// through other paths, so none of them gets a field that would do nothing.
    /// </summary>
    internal static readonly Guid[] ItemAccessibilityTargets =
    [
        ComponentSchemaAliases.FeatureItemKey,
        ComponentSchemaAliases.CardItemKey,
        ComponentSchemaAliases.LogoItemKey,
        ComponentSchemaAliases.TeamMemberKey,
        ComponentSchemaAliases.ScheduleSessionKey,
        ComponentSchemaAliases.CaseStudyItemKey,
    ];

    /// <summary>
    /// 0.104 (#435, #436): every section whose heading is a header introducing the block, so an editor can switch
    /// that header off and close the section with a block of its own. Derived from the heading targets, so a new
    /// section with a section header gets both without a second list to keep in step. The Hero and the CTA Banner
    /// are the two exceptions: their heading is the block's own content, hiding it would blank the block, and
    /// neither has anything left to close.
    /// </summary>
    internal static readonly Guid[] IntroOutroCompositionTargets =
    [
        .. HeadingCompositionTargets.Where(key =>
            key != ComponentSchemaAliases.HeroContentKey && key != ComponentSchemaAliases.CtaBannerContentKey),
    ];

    private static readonly Guid[] ChromeCompositionTargets =
    [
        ComponentSchemaAliases.TextSectionSettingsKey,
        ComponentSchemaAliases.FeatureGridSettingsKey,
        ComponentSchemaAliases.CardGridSettingsKey,
        ComponentSchemaAliases.ContentMediaSettingsKey,
        ComponentSchemaAliases.CtaBannerSettingsKey,
        ComponentSchemaAliases.FaqSettingsKey,
        ComponentSchemaAliases.TestimonialsSettingsKey,
        ComponentSchemaAliases.StatisticsSettingsKey,
        ComponentSchemaAliases.LogoCloudSettingsKey,
        ComponentSchemaAliases.PricingSettingsKey,
        ComponentSchemaAliases.ImageGallerySettingsKey,
        ComponentSchemaAliases.InstagramFeedSettingsKey,
        ComponentSchemaAliases.IconListSettingsKey,
        ComponentSchemaAliases.RelatedContentSettingsKey,
        ComponentSchemaAliases.VideoEmbedSettingsKey,
        ComponentSchemaAliases.TabsSettingsKey,
        ComponentSchemaAliases.TeamSettingsKey,
        ComponentSchemaAliases.ProcessSettingsKey,
        ComponentSchemaAliases.CountdownSettingsKey,
        ComponentSchemaAliases.ScheduleSettingsKey,
        ComponentSchemaAliases.CaseStudySettingsKey,
        ComponentSchemaAliases.MapSettingsKey,
        ComponentSchemaAliases.EmbedSettingsKey,
        ComponentSchemaAliases.HtmlEmbedSettingsKey,
        ComponentSchemaAliases.SiteMapSettingsKey,
        ComponentSchemaAliases.CodeSettingsKey,
        // Hero keeps its own variant DT (HeroVariant) but shares chrome fields.
        ComponentSchemaAliases.HeroSettingsKey,
    ];

    private async Task EnsureElementCompositionsAsync(
        StarterKitDataTypeSet dts,
        IDataType buttonGroup,
        List<string> created,
        List<string> skipped,
        CancellationToken cancellationToken)
    {
        IContentType heading = await EnsureElementAsync(
                ComponentSchemaAliases.BlockHeadingCompositionKey,
                ComponentSchemaAliases.BlockHeadingComposition,
                "UMBFY Block Heading",
                "Shared heading field for marketing blocks (composition).",
                "icon-font",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    FullWidthProp(
                        "heading",
                        "Heading",
                        dts.Heading,
                        "content",
                        "Content",
                        0,
                        "Title, HTML tag, optional eyebrow, weight and line."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IContentType actions = await EnsureElementAsync(
                ComponentSchemaAliases.BlockActionsCompositionKey,
                ComponentSchemaAliases.BlockActionsComposition,
                "UMBFY Block Actions",
                "Shared button group for marketing blocks (composition).",
                "icon-link",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    FullWidthProp(
                        "buttons",
                        "Buttons",
                        buttonGroup,
                        "content",
                        "Content",
                        0,
                        "Call-to-action buttons for this block."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IContentType chrome = await EnsureElementAsync(
                ComponentSchemaAliases.BlockChromeCompositionKey,
                ComponentSchemaAliases.BlockChromeComposition,
                "UMBFY Block Chrome",
                "Shared background, spacing and responsive settings (composition). Variant stays on each block.",
                "icon-palette",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    FullWidthProp("sectionStyle", "Section style", dts.SectionStyle, "appearance", "Design", 0),
                    FullWidthProp("background", "Background", dts.Background, "appearance", "Design", 1),
                    FullWidthProp("spacing", "Spacing", dts.Spacing, "layout", "Layout", 10),
                    FullWidthProp("responsive", "Visibility", dts.Responsive, "responsive", "Responsive", 0),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);
        await ReconcileChromeCompositionAsync(created, cancellationToken).ConfigureAwait(false);
        await EnsurePropertyLabelsAsync(ComponentSchemaAliases.BlockChromeCompositionKey, SettingsLabels, created, cancellationToken).ConfigureAwait(false);
        chrome = _contentTypes.Get(ComponentSchemaAliases.BlockChromeCompositionKey) ?? chrome;

        IContentType accessibility = await EnsureElementAsync(
                ComponentSchemaAliases.ItemAccessibilityCompositionKey,
                ComponentSchemaAliases.ItemAccessibilityComposition,
                "UMBFY Item Accessibility",
                "Shared accessible label for a linked item (composition).",
                "icon-eye",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    Prop(
                        ComponentSchemaAliases.AccessibleLabelAlias,
                        "Accessible Label",
                        dts.TextBox,
                        "content",
                        "Content",
                        20,
                        "What a screen reader announces instead of the link text, e.g. \"Read the Northwind case study\" where the link reads \"Read more\". Leave empty to announce the link text."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IContentType intro = await EnsureElementAsync(
                ComponentSchemaAliases.BlockIntroCompositionKey,
                ComponentSchemaAliases.BlockIntroComposition,
                "UMBFY Block Intro",
                "Shared switch for the section intro the Heading composition owns (composition).",
                "icon-arrow-up",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    // The heading stays owned by the Heading composition; only the switch is new, so there is no
                    // second heading in Content. Before the switch existed the intro always showed, so an empty
                    // value means "show" wherever it is read.
                    Prop(
                        ComponentSchemaAliases.ShowIntroAlias,
                        "Show intro",
                        dts.TrueFalse,
                        "content",
                        "Content",
                        -1,
                        "Off hides the heading, eyebrow and description without clearing them."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        IContentType outro = await EnsureElementAsync(
                ComponentSchemaAliases.BlockOutroCompositionKey,
                ComponentSchemaAliases.BlockOutroComposition,
                "UMBFY Block Outro",
                "Shared closing block under a section: heading, description and buttons (composition).",
                "icon-arrow-down",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    Prop(
                        ComponentSchemaAliases.ShowOutroAlias,
                        "Show outro",
                        dts.TrueFalse,
                        "content",
                        "Content",
                        90,
                        "Adds a closing block under this section. Off hides it without clearing what it holds."),
                    FullWidthProp(
                        ComponentSchemaAliases.OutroHeadingAlias,
                        "Outro heading",
                        dts.Heading,
                        "content",
                        "Content",
                        91,
                        "Title, HTML tag, optional eyebrow, weight and line for the closing block."),
                    FullWidthProp(
                        ComponentSchemaAliases.OutroDescriptionAlias,
                        "Outro text",
                        dts.RichText,
                        "content",
                        "Content",
                        92,
                        "Rich text under the closing heading."),
                    FullWidthProp(
                        ComponentSchemaAliases.OutroButtonsAlias,
                        "Outro buttons",
                        buttonGroup,
                        "content",
                        "Content",
                        93,
                        "Call-to-action buttons for the closing block."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        // 0.105: the intro's text joins its switch and heading in a composition. Every section that introduces its
        // body with a "description" gets it; Text Section and FAQ keep their own "introduction", Content + Media has
        // none. Block values are stored by alias, so moving the property keeps every block's text.
        IContentType introText = await EnsureElementAsync(
                ComponentSchemaAliases.BlockIntroTextCompositionKey,
                ComponentSchemaAliases.BlockIntroTextComposition,
                "UMBFY Block Intro Text",
                "Shared text under a section's heading (composition).",
                "icon-paragraph",
                SchemaFolderCatalog.DocCompositionsKey,
                [
                    Prop("description", "Description", dts.Description, "content", "Content", 2, "Short paragraph under the heading."),
                ],
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        foreach (Guid key in HeadingCompositionTargets)
        {
            await AttachCompositionAsync(key, heading, ["heading"], created, cancellationToken).ConfigureAwait(false);
        }

        foreach (Guid key in ItemAccessibilityTargets)
        {
            await AttachCompositionAsync(
                    key,
                    accessibility,
                    [ComponentSchemaAliases.AccessibleLabelAlias],
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        // 0.104 (#435): the intro switch is drawn by the Default-On Toggle, because an empty value means "show"
        // — the state of every block saved before the switch existed. Umbraco's own toggle draws an empty value
        // off, so the editor disagreed with the page and the first click appeared to do nothing. Same editor
        // schema and the same integer storage, so saved choices are kept; only properties still on the package's
        // True/False are moved (a site's own data type is left alone).
        IDataType showIntroToggle = await _siteDataTypes.EnsureConfiguredEditorAsync(
                SiteBuilderAliases.ShowIntroToggleDataTypeKey,
                "UMBFY - Show (on unless turned off)",
                Constants.PropertyEditors.Aliases.Boolean,
                PropertyEditorCatalog.DefaultOnToggle,
                SchemaFolderCatalog.DtContentKey,
                ValueStorageType.Integer,
                new Dictionary<string, object> { ["default"] = true },
                created,
                skipped,
                cancellationToken)
            .ConfigureAwait(false);

        await RepointPropertyAsync(
                ComponentSchemaAliases.BlockIntroCompositionKey,
                ComponentSchemaAliases.ShowIntroAlias,
                showIntroToggle,
                [dts.TrueFalse.Key],
                created,
                cancellationToken)
            .ConfigureAwait(false);

        foreach (Guid key in IntroOutroCompositionTargets)
        {
            await AttachCompositionAsync(key, intro, [ComponentSchemaAliases.ShowIntroAlias], created, cancellationToken)
                .ConfigureAwait(false);
            if (HasPackageDescription(key, dts.Description.Key))
            {
                await MoveDescriptionToIntroTextAsync(key, introText, created, cancellationToken).ConfigureAwait(false);
            }
            await AttachCompositionAsync(
                    key,
                    outro,
                    [
                        ComponentSchemaAliases.ShowOutroAlias,
                        ComponentSchemaAliases.OutroHeadingAlias,
                        ComponentSchemaAliases.OutroDescriptionAlias,
                        ComponentSchemaAliases.OutroButtonsAlias,
                    ],
                    created,
                    cancellationToken)
                .ConfigureAwait(false);
        }

        foreach (Guid key in ActionsCompositionTargets)
        {
            await AttachCompositionAsync(key, actions, ["buttons"], created, cancellationToken).ConfigureAwait(false);
        }

        foreach (Guid key in ChromeCompositionTargets)
        {
            await AttachCompositionAsync(key, chrome, ["sectionStyle", "background", "spacing", "responsive"], created, cancellationToken)
                .ConfigureAwait(false);
        }
    }

    /// <summary>
    /// 0.105: true when the section's own "description" is still on the package's Description data type, so moving it
    /// into the Intro Text composition changes nothing an editor sees. A site that pointed it at its own data type
    /// keeps it, as with every repoint (ADR-0011).
    /// </summary>
    private bool HasPackageDescription(Guid elementKey, Guid descriptionDataTypeKey) =>
        _contentTypes.Get(elementKey) is { } element
        && element.PropertyTypes.FirstOrDefault(p => string.Equals(p.Alias, "description", StringComparison.OrdinalIgnoreCase)) is { } own
        && own.DataTypeKey == descriptionDataTypeKey;

    /// <summary>
    /// 0.105: removes the section's own "description" and attaches the Intro Text composition, which brings the same
    /// alias back on the same data type. Block values are stored by alias, so every block keeps its text.
    /// (<see cref="IsLocallyDefinedProperty"/> reads <c>CompositionPropertyTypes</c>, which also lists a type's own
    /// properties, so <see cref="AttachCompositionAsync"/> never strips one; this does it explicitly, for this one
    /// field only, and leaves the other attachments as they have always behaved.)
    /// </summary>
    private async Task MoveDescriptionToIntroTextAsync(Guid elementKey, IContentType introText, List<string> created, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(elementKey) is not { } element || element.ContentTypeCompositionExists(introText.Alias))
        {
            return;
        }

        // One save: the own field goes and the composition that brings it back comes in together, so a failure
        // leaves the section exactly as it was (and the next start tries again).
        element.RemovePropertyType("description");
        try
        {
            if (!element.AddContentType(introText))
            {
                _logger.LogWarning("Could not attach the Intro Text composition to {Element}; its description stays its own.", element.Alias);
                return;
            }
        }
        catch (InvalidCompositionException ex)
        {
            _logger.LogWarning(ex, "Could not attach the Intro Text composition to {Element}; its description stays its own.", element.Alias);
            return;
        }

        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(element, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(element.Alias + ":" + introText.Alias + ":composition");
        }
        else
        {
            _logger.LogWarning("Could not move {Element}'s description to the Intro Text composition: {Status}", element.Alias, update.Result);
        }
    }

    /// <summary>Tabs of the Block Chrome composition: the same aliases and names as every settings element.</summary>
    internal static readonly (string Alias, string Name, string Property, int Sort)[] ChromeCompositionTabs =
    [
        ("appearance", "Design", "background", 1),
        ("layout", "Layout", "spacing", 10),
        ("responsive", "Responsive", "responsive", 0),
    ];

    /// <summary>
    /// 0.77: the composition shipped its own "Appearance" (background, spacing) and "Responsive" tabs. The backoffice
    /// merges composed tabs by name, so 21 blocks showed Design, Appearance, Layout and Responsive. Background now sits
    /// in Design (after Style), Spacing in Layout and Visibility in Responsive, as on blocks without the composition.
    /// </summary>
    private async Task ReconcileChromeCompositionAsync(List<string> created, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_contentTypes.Get(ComponentSchemaAliases.BlockChromeCompositionKey) is not { } chrome)
        {
            return;
        }

        bool dirty = false;
        foreach ((string alias, string name, string property, int sort) in ChromeCompositionTabs)
        {
            if (chrome.PropertyTypes.FirstOrDefault(p => p.Alias == property) is not { } type)
            {
                continue;
            }

            if (FindGroup(chrome, alias) is null)
            {
                chrome.AddPropertyGroup(alias, name);
                dirty = true;
            }

            PropertyGroup group = FindGroup(chrome, alias)!;
            int groupSort = SettingsTabs.First(t => t.Alias == alias).Sort;
            if (group.Name != name || group.SortOrder != groupSort || group.Type != PropertyGroupType.Tab)
            {
                group.Name = name;
                group.SortOrder = groupSort;
                group.Type = PropertyGroupType.Tab;
                dirty = true;
            }

            if (!(group.PropertyTypes?.Contains(property) ?? false))
            {
                chrome.MovePropertyType(property, alias);
                dirty = true;
            }

            if (type.SortOrder != sort)
            {
                type.SortOrder = sort;
                dirty = true;
            }
        }

        if (!dirty)
        {
            return;
        }

        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(chrome, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(chrome.Alias + ":tabs");
        }
        else
        {
            _logger.LogWarning("Could not arrange the tabs of {Alias}: {Status}", chrome.Alias, update.Result);
        }
    }

    /// <summary>
    /// Moves locally defined shared properties onto a composition. Content JSON aliases are unchanged.
    /// Umbraco requires local duplicates to be removed <em>and saved</em> before AddContentType,
    /// otherwise InvalidCompositionException is thrown for the same alias.
    /// </summary>
    private async Task AttachCompositionAsync(
        Guid elementKey,
        IContentType composition,
        IReadOnlyList<string> ownedAliases,
        List<string> created,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IContentType? element = _contentTypes.Get(elementKey);
        if (element is null)
        {
            return;
        }

        if (element.ContentTypeCompositionExists(composition.Alias))
        {
            return;
        }

        // Phase 1 — strip locally owned aliases, then persist (AddContentType validates against saved state).
        bool removedLocal = false;
        foreach (string alias in ownedAliases)
        {
            if (!IsLocallyDefinedProperty(element, alias))
            {
                continue;
            }

            element.RemovePropertyType(alias);
            removedLocal = true;
        }

        if (removedLocal)
        {
            Attempt<ContentTypeOperationStatus> strip =
                await _contentTypes.UpdateAsync(element, Constants.Security.SuperUserKey).ConfigureAwait(false);
            if (!strip.Success)
            {
                _logger.LogWarning(
                    "Could not remove local properties before attaching {Composition} to {Element}: {Status}",
                    composition.Alias,
                    element.Alias,
                    strip.Result);
                return;
            }

            element = _contentTypes.Get(elementKey);
            if (element is null || element.ContentTypeCompositionExists(composition.Alias))
            {
                return;
            }
        }

        // Another composition (or a failed strip) still owns an alias — do not attach.
        foreach (string alias in ownedAliases)
        {
            if (element.PropertyTypeExists(alias))
            {
                created.Add(element.Alias + ":" + composition.Alias + ":skipped-alias-" + alias);
                return;
            }
        }

        // Phase 2 — attach composition and persist.
        try
        {
            if (!element.AddContentType(composition))
            {
                return;
            }
        }
        catch (InvalidCompositionException ex)
        {
            _logger.LogWarning(
                ex,
                "Skipping composition {Composition} on {Element} due to property alias conflict.",
                composition.Alias,
                element.Alias);
            created.Add(element.Alias + ":" + composition.Alias + ":conflict");
            return;
        }

        Attempt<ContentTypeOperationStatus> update =
            await _contentTypes.UpdateAsync(element, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (update.Success)
        {
            created.Add(element.Alias + ":" + composition.Alias + ":composition");
        }
        else
        {
            _logger.LogWarning(
                "Could not attach composition {Composition} to {Element}: {Status}",
                composition.Alias,
                element.Alias,
                update.Result);
        }
    }

    /// <summary>True when the alias exists on this element type itself (not only via a composition).</summary>
    private static bool IsLocallyDefinedProperty(IContentType element, string alias)
    {
        if (!element.PropertyTypeExists(alias))
        {
            return false;
        }

        // CompositionPropertyTypes = inherited only; local declarations are the remainder.
        return element.CompositionPropertyTypes.All(p =>
            !string.Equals(p.Alias, alias, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Ensures visual / appearance property editors use label-on-top (full width) on existing elements.
    /// </summary>
    private async Task EnsureVisualEditorsFullWidthAsync(List<string> created, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        HashSet<Guid> keys = HeadingCompositionTargets
            .Concat(ActionsCompositionTargets)
            .Concat(ChromeCompositionTargets)
            .Concat(
            [
                ComponentSchemaAliases.ButtonElementKey,
                ComponentSchemaAliases.BlockHeadingCompositionKey,
                ComponentSchemaAliases.BlockActionsCompositionKey,
                ComponentSchemaAliases.BlockChromeCompositionKey,
            ])
            .ToHashSet();

        foreach (Guid key in keys)
        {
            IContentType? type = _contentTypes.Get(key);
            if (type is null)
            {
                continue;
            }

            bool dirty = false;
            foreach (PropertyGroup group in type.PropertyGroups)
            {
                bool visualGroup = string.Equals(group.Alias, "appearance", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(group.Alias, "responsive", StringComparison.OrdinalIgnoreCase);

                foreach (IPropertyType property in group.PropertyTypes ?? Enumerable.Empty<IPropertyType>())
                {
                    if (property.LabelOnTop)
                    {
                        continue;
                    }

                    if (!visualGroup && !FullWidthPropertyAliases.Contains(property.Alias))
                    {
                        continue;
                    }

                    property.LabelOnTop = true;
                    dirty = true;
                }
            }

            if (!dirty)
            {
                continue;
            }

            Attempt<ContentTypeOperationStatus> update =
                await _contentTypes.UpdateAsync(type, Constants.Security.SuperUserKey).ConfigureAwait(false);
            if (update.Success)
            {
                created.Add(type.Alias + ":full-width");
            }
            else
            {
                _logger.LogWarning("Could not set full-width editors on {Alias}: {Status}", type.Alias, update.Result);
            }
        }
    }
}
