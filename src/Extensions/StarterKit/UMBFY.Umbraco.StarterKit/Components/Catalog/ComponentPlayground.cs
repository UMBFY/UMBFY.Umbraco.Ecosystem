namespace UMBFY.Umbraco.StarterKit.Components;

/// <summary>
/// Editor-facing playground groups (SK-NEXT-01). Distinct from registry <see cref="ComponentCategory"/>
/// ids so Block Grid / schema categories stay stable.
/// </summary>
public sealed record ComponentPlaygroundGroup(
    string Id,
    string DisplayName,
    string Description,
    int SortOrder,
    string Icon)
{
    public static ComponentPlaygroundGroup Layout { get; } =
        new("layout", "Layout", "Structural layout, columns and spacing.", 10, "icon-layout");

    public static ComponentPlaygroundGroup Content { get; } =
        new("content", "Content", "Heroes, text, features, cards and listings.", 20, "icon-article");

    public static ComponentPlaygroundGroup Media { get; } =
        new("media", "Media", "Galleries, video and images.", 30, "icon-pictures-alt");

    public static ComponentPlaygroundGroup Navigation { get; } =
        new("navigation", "Navigation", "Header, footer, menus and global chrome.", 40, "icon-navigation");

    public static ComponentPlaygroundGroup Interactive { get; } =
        new("interactive", "Interactive", "CTAs, FAQ, tabs, countdown and actions.", 50, "icon-interaction");

    public static ComponentPlaygroundGroup Forms { get; } =
        new("forms", "Forms", "Contact and lead-generation forms.", 60, "icon-mailbox");

    public static ComponentPlaygroundGroup Integrations { get; } =
        new("integrations", "Integrations", "Maps, embeds and third-party services.", 70, "icon-plugin");

    public static ComponentPlaygroundGroup Commerce { get; } =
        new("commerce", "Commerce", "Pricing and commercial presentation.", 80, "icon-trophy");

    public static IReadOnlyList<ComponentPlaygroundGroup> All { get; } =
    [
        Layout, Content, Media, Navigation, Interactive, Forms, Integrations, Commerce,
    ];

    public static ComponentPlaygroundGroup? TryGet(string id) =>
        All.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>Maps a registry component id/category to a playground group.</summary>
    public static string ResolveGroupId(IComponentDescriptor component) =>
        ResolveGroupId(component.Id, component.Category);

    public static string ResolveGroupId(string componentId, string registryCategory)
    {
        if (componentId is StarterKitConstants.PricingTableComponentId)
        {
            return Commerce.Id;
        }

        if (componentId is StarterKitConstants.FaqAccordionComponentId
            or StarterKitConstants.TabsComponentId
            or StarterKitConstants.CountdownComponentId
            or StarterKitConstants.ButtonGroupComponentId
            or StarterKitConstants.CtaBannerComponentId)
        {
            return Interactive.Id;
        }

        if (componentId is StarterKitConstants.VideoEmbedComponentId)
        {
            // Embeds stay under Media until a dedicated Integrations catalog ships.
            return Media.Id;
        }

        if (componentId is StarterKitConstants.InstagramFeedComponentId)
        {
            return Integrations.Id;
        }

        return registryCategory switch
        {
            "layout" => Layout.Id,
            "media" => Media.Id,
            "navigation" => Navigation.Id,
            "cta" => Interactive.Id,
            "advanced" => Integrations.Id,
            "heroes" or "content" or "features" or "cards" => Content.Id,
            _ => Content.Id,
        };
    }
}

/// <summary>Validation / availability label shown in the playground.</summary>
public static class ComponentValidationStatus
{
    public const string Validated = "validated";
    public const string Partial = "partial";
    public const string Utility = "utility";
    public const string Planned = "planned";
}

/// <summary>Enriched catalogue entry for the Component Playground API.</summary>
public sealed record ComponentPlaygroundEntry(
    string Id,
    string Name,
    string Description,
    string Icon,
    string RegistryCategory,
    string PlaygroundGroup,
    IReadOnlyList<string> Keywords,
    string ContentElementAlias,
    string SettingsElementAlias,
    string ViewFolder,
    string DefaultVariantId,
    string RenderingStrategy,
    IReadOnlyList<ComponentPlaygroundVariant> Variants,
    IReadOnlyList<string> Capabilities,
    IReadOnlyList<string> RequiredAssetDependencies,
    string ValidationStatus,
    bool PreviewAvailable,
    bool Registered,
    string? Notes);

public sealed record ComponentPlaygroundVariant(string Id, string Name, string Description);

/// <summary>Builds playground DTOs over the registry plus known utility blocks.</summary>
public interface IComponentPlayground
{
    IReadOnlyList<ComponentPlaygroundGroup> Groups { get; }

    IReadOnlyList<ComponentPlaygroundEntry> GetEntries(string? groupId = null, string? query = null);

    ComponentPlaygroundEntry? TryGet(string componentId);
}

public sealed class ComponentPlayground : IComponentPlayground
{
    private readonly IComponentRegistry _registry;

    public ComponentPlayground(IComponentRegistry registry)
    {
        _registry = registry;
    }

    public IReadOnlyList<ComponentPlaygroundGroup> Groups => ComponentPlaygroundGroup.All;

    public IReadOnlyList<ComponentPlaygroundEntry> GetEntries(string? groupId = null, string? query = null)
    {
        IEnumerable<ComponentPlaygroundEntry> entries = RegisteredEntries().Concat(UtilityEntries());

        if (!string.IsNullOrWhiteSpace(groupId))
        {
            entries = entries.Where(e => string.Equals(e.PlaygroundGroup, groupId, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            string needle = query.Trim();
            entries = entries.Where(e =>
                e.Name.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                e.Description.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                e.Id.Contains(needle, StringComparison.OrdinalIgnoreCase) ||
                e.Keywords.Any(k => k.Contains(needle, StringComparison.OrdinalIgnoreCase)) ||
                e.ContentElementAlias.Contains(needle, StringComparison.OrdinalIgnoreCase));
        }

        return entries
            .OrderBy(e => ComponentPlaygroundGroup.TryGet(e.PlaygroundGroup)?.SortOrder ?? 999)
            .ThenBy(e => e.Name, StringComparer.Ordinal)
            .ToArray();
    }

    public ComponentPlaygroundEntry? TryGet(string componentId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(componentId);
        return GetEntries().FirstOrDefault(e =>
            string.Equals(e.Id, componentId, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(e.ContentElementAlias, componentId, StringComparison.OrdinalIgnoreCase));
    }

    private IEnumerable<ComponentPlaygroundEntry> RegisteredEntries() =>
        _registry.GetAll().Select(MapRegistered);

    private static ComponentPlaygroundEntry MapRegistered(IComponentDescriptor c)
    {
        bool siteScoped = IsSiteScoped(c.Id);
        bool previewable = (c.Capabilities & ComponentCapability.Previewable) == ComponentCapability.Previewable
            && !siteScoped;
        return new ComponentPlaygroundEntry(
            Id: c.Id,
            Name: c.Name,
            Description: c.Description,
            Icon: c.Icon,
            RegistryCategory: c.Category,
            PlaygroundGroup: ComponentPlaygroundGroup.ResolveGroupId(c),
            Keywords: c.Keywords,
            ContentElementAlias: c.ContentElementAlias,
            SettingsElementAlias: c.SettingsElementAlias,
            ViewFolder: c.ViewFolder,
            DefaultVariantId: c.DefaultVariantId,
            RenderingStrategy: c.RenderingStrategy.ToString(),
            Variants: c.SupportedVariants.Select(v => new ComponentPlaygroundVariant(v.Id, v.Name, v.Description)).ToArray(),
            Capabilities: CapabilityNames(c.Capabilities),
            RequiredAssetDependencies: c.RequiredAssetDependencies,
            ValidationStatus: ComponentValidationStatus.Validated,
            PreviewAvailable: previewable || siteScoped,
            Registered: true,
            Notes: siteScoped
                ? "Site-scoped / layout chrome — configure on Navigation nodes or Block Grid. Preview shows a configure note."
                : null);
    }

    private static IEnumerable<ComponentPlaygroundEntry> UtilityEntries() =>
    [
        Utility(
            "umbfy.utility.image",
            "Image",
            "Single image with caption and ratio options.",
            "icon-picture",
            ComponentPlaygroundGroup.Media.Id,
            "umbfyImage",
            "Image",
            "Site Builder utility block (not in the component registry)."),
        Utility(
            "umbfy.utility.spacer",
            "Spacer",
            "Vertical spacing and optional divider.",
            "icon-navigation-vertical",
            ComponentPlaygroundGroup.Layout.Id,
            "umbfySpacer",
            "Spacer",
            "Site Builder utility block (not in the component registry)."),
        Utility(
            "umbfy.utility.contact-form",
            "Contact Form",
            "Lead form with style presets and email submissions.",
            "icon-mailbox",
            ComponentPlaygroundGroup.Forms.Id,
            "umbfyContactForm",
            "ContactForm",
            "Schema block with markup renderer; submissions appear on the Starter Sites dashboard."),
        Utility(
            "umbfy.utility.newsletter",
            "Newsletter Signup",
            "Footer/section newsletter capture with provider targeting.",
            "icon-message",
            ComponentPlaygroundGroup.Forms.Id,
            "umbfyNewsletterSignup",
            "Newsletter",
            "Schema block with markup renderer; configure newsletter target on the block."),
        Utility(
            "umbfy.planned.maps",
            "Maps",
            "Google Maps / OpenStreetMap locations and markers.",
            "icon-map-location",
            ComponentPlaygroundGroup.Integrations.Id,
            "",
            "",
            "Planned for SK-NEXT-03. Not available yet.",
            status: ComponentValidationStatus.Planned,
            preview: false),
    ];

    private static ComponentPlaygroundEntry Utility(
        string id,
        string name,
        string description,
        string icon,
        string group,
        string elementAlias,
        string viewFolder,
        string notes,
        string status = ComponentValidationStatus.Utility,
        bool preview = false) =>
        new(
            Id: id,
            Name: name,
            Description: description,
            Icon: icon,
            RegistryCategory: "utility",
            PlaygroundGroup: group,
            Keywords: [name.ToLowerInvariant(), "utility"],
            ContentElementAlias: elementAlias,
            SettingsElementAlias: string.IsNullOrEmpty(elementAlias) ? "" : elementAlias + "Settings",
            ViewFolder: viewFolder,
            DefaultVariantId: "default",
            RenderingStrategy: RenderingStrategy.RazorPartial.ToString(),
            Variants: [new ComponentPlaygroundVariant("default", "Default", "")],
            Capabilities: [],
            RequiredAssetDependencies: ["theme-css"],
            ValidationStatus: status,
            PreviewAvailable: preview,
            Registered: false,
            Notes: notes);

    private static bool IsSiteScoped(string componentId) =>
        componentId is StarterKitConstants.HeaderComponentId
            or StarterKitConstants.FooterComponentId
            or StarterKitConstants.NavigationComponentId
            or StarterKitConstants.BrandingComponentId
            or StarterKitConstants.BreadcrumbsComponentId
            or StarterKitConstants.SocialLinksComponentId
            or StarterKitConstants.ButtonGroupComponentId
            or StarterKitConstants.SectionContainerComponentId
            or StarterKitConstants.ColumnsComponentId;

    private static IReadOnlyList<string> CapabilityNames(ComponentCapability caps)
    {
        List<string> names = [];
        if (caps.HasFlag(ComponentCapability.SupportsVariants)) names.Add("variants");
        if (caps.HasFlag(ComponentCapability.SupportsAppearanceTokens)) names.Add("appearance");
        if (caps.HasFlag(ComponentCapability.SupportsNesting)) names.Add("nesting");
        if (caps.HasFlag(ComponentCapability.Previewable)) names.Add("previewable");
        if (caps.HasFlag(ComponentCapability.SupportsButtonGroup)) names.Add("buttons");
        if (caps.HasFlag(ComponentCapability.SupportsResponsive)) names.Add("responsive");
        if (caps.HasFlag(ComponentCapability.SupportsTracking)) names.Add("tracking");
        return names;
    }
}
