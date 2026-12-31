using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.DesignSystem;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

public sealed record FeatureGridContent(
    string Heading,
    IReadOnlyList<FeatureItem> Items,
    string? Eyebrow = null,
    string? Description = null,
    UmbfyButtonGroup? Buttons = null,
    int HeadingLevel = 2,
    int Columns = 3,
    // Columns on desktops after the Grid Layout setting (0 = Columns). Featured First only spans two rows from 3 up.
    int DesktopColumns = 0);

public sealed record CardGridContent(
    string Heading,
    IReadOnlyList<CardItem> Items,
    string? Eyebrow = null,
    string? Description = null,
    UmbfyButtonGroup? Buttons = null,
    int HeadingLevel = 2,
    int Columns = 3,
    CardDataSourceMode DataSource = CardDataSourceMode.Manual);

public sealed record ContentMediaContent(
    string Heading,
    string? Eyebrow = null,
    string? RichTextHtml = null,
    string? MediaUrl = null,
    string? MediaAlt = null,
    UmbfyButtonGroup? Buttons = null,
    int HeadingLevel = 2,
    // 0.83: a video shown instead of the image (the image, or the video's own poster, is its poster).
    MediaSourceKind VideoKind = MediaSourceKind.None,
    string? VideoUrl = null,
    string? EmbedUrl = null,
    string? PosterUrl = null,
    bool WaitsForConsent = false)
{
    public bool HasVideo => VideoKind is MediaSourceKind.Video && !string.IsNullOrWhiteSpace(VideoUrl)
        || VideoKind is MediaSourceKind.YouTube or MediaSourceKind.Vimeo && !string.IsNullOrWhiteSpace(EmbedUrl);

    public bool HasMedia => HasVideo || !string.IsNullOrWhiteSpace(MediaUrl);
}

public sealed record CtaBannerContent(
    string Heading,
    string? Eyebrow = null,
    string? Description = null,
    string? MediaUrl = null,
    string? MediaAlt = null,
    UmbfyButtonGroup? Buttons = null,
    int HeadingLevel = 2);

public sealed record FaqAccordionContent(
    string Heading,
    IReadOnlyList<FaqItem> Items,
    string? Introduction = null,
    bool AllowMultipleOpen = true,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    bool StructuredData = false);

public sealed record TestimonialsContent(
    string Heading,
    IReadOnlyList<TestimonialItem> Items,
    string? Description = null,
    int HeadingLevel = 2);

public sealed record StatisticsContent(
    string Heading,
    IReadOnlyList<StatisticItem> Items,
    string? Description = null,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    bool CountUp = false);

public sealed record LogoCloudContent(
    string Heading,
    IReadOnlyList<LogoItem> Items,
    string? Description = null,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    string LogoColour = "greyscale",
    string LogoSize = "medium");

public sealed record PricingTableContent(
    string Heading,
    IReadOnlyList<PricingPlan> Plans,
    string? Description = null,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    PricingBilling? Billing = null);

/// <summary>
/// The monthly / yearly switch above the plans (0.85). Shown only when a plan has a yearly price.
/// </summary>
public sealed record PricingBilling(
    string MonthlyLabel = "Monthly",
    string YearlyLabel = "Yearly",
    string? YearlyNote = null,
    bool StartOnYearly = false);

public sealed record ImageGalleryContent(
    string Heading,
    IReadOnlyList<GalleryItem> Items,
    string? Description = null,
    bool EnableLightbox = false,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    string ImageShape = "auto");

/// <summary>
/// Instagram Feed (0.100). Authorized connection media, or curated public post URLs when no connection is set.
/// Curated mode is never presented as an automatic public feed.
/// </summary>
public sealed record InstagramFeedContent(
    string Heading,
    Guid? ConnectionId = null,
    string? InstagramUsername = null,
    IReadOnlyList<InstagramFeedTile>? Items = null,
    IReadOnlyList<string>? ManualPostUrls = null,
    string? Description = null,
    int MaxPosts = 9,
    bool ShowCaptions = true,
    bool ShowInstagramIcon = true,
    bool ShowReels = true,
    bool ShowFollowButton = true,
    string ImageShape = "1-1",
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null);

public sealed record InstagramFeedTile(
    string Id,
    string Permalink,
    string? ImageUrl,
    string? Caption = null,
    bool IsReel = false,
    DateTimeOffset? Timestamp = null);

public sealed record IconListContent(
    string Heading,
    IReadOnlyList<FeatureItem> Items,
    string? Description = null,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    string IconStyle = "plain",
    int Columns = 3);

public sealed record RelatedContentSection(
    string Heading,
    IReadOnlyList<CardItem> Items,
    string? Description = null,
    int MaxItems = 6,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    bool HideImages = false,
    bool HideDates = false,
    bool HideExcerpts = false,
    int Columns = 3);

/// <summary>
/// Video Embed. YouTube / Vimeo play in an allow-listed iframe (<see cref="Provider"/> + <see cref="EmbedUrl"/>);
/// since 0.92 a video file from Media plays in a native player (<see cref="VideoUrl"/>).
/// </summary>
public sealed record VideoEmbedContent(
    string Heading,
    ApprovedVideoProvider Provider,
    string? EmbedUrl = null,
    string? PosterUrl = null,
    string? Caption = null,
    string AspectRatio = "16/9",
    int HeadingLevel = 2,
    string? VideoUrl = null,
    string? Description = null,
    UmbfyButtonGroup? Buttons = null,
    string? Title = null,
    bool WaitsForConsent = false)
{
    public bool HasFile => !string.IsNullOrWhiteSpace(VideoUrl);

    public bool HasEmbed => Provider != ApprovedVideoProvider.None && !string.IsNullOrWhiteSpace(EmbedUrl);

    public bool HasVideo => HasFile || HasEmbed;

    /// <summary>The player's accessible name: Title (the video's alt text), else the heading, else "Video".</summary>
    public string PlayerTitle => !string.IsNullOrWhiteSpace(Title) ? Title!
        : !string.IsNullOrWhiteSpace(Heading) ? Heading : "Video";
}

public sealed record TabsContent(
    string Heading,
    IReadOnlyList<TabItem> Items,
    int DefaultActiveIndex = 0,
    int HeadingLevel = 2,
    string? Description = null);

public sealed record TeamContent(
    string Heading,
    IReadOnlyList<TeamMember> Members,
    string? Eyebrow = null,
    string? Description = null,
    int HeadingLevel = 2,
    int Columns = 3,
    UmbfyButtonGroup? Buttons = null,
    string PhotoShape = "square");

public sealed record ProcessContent(
    string Heading,
    IReadOnlyList<StepItem> Steps,
    string? Eyebrow = null,
    string? Description = null,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null);

/// <summary>
/// Map &amp; Location (0.96). <see cref="Point"/> and <see cref="Address"/> are validated; the provider URLs are built by
/// <see cref="MapLayout"/>. <see cref="Texts"/> are the visitor-facing words (translatable).
/// </summary>
public sealed record MapContent(
    string Heading,
    string? Eyebrow = null,
    string? Description = null,
    string? LocationName = null,
    IReadOnlyList<string>? Address = null,
    MapPoint? Point = null,
    string? Phone = null,
    string? Email = null,
    IReadOnlyList<string>? OpeningHours = null,
    bool Directions = true,
    string Provider = "openstreetmap",
    string Zoom = "neighbourhood",
    string Height = "medium",
    string Load = "click",
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    MapTexts? Texts = null,
    string? Language = null)
{
    public IReadOnlyList<string> AddressLines => Address ?? [];

    public IReadOnlyList<string> HoursLines => OpeningHours ?? [];

    public bool HasDetails => LocationName is not null || AddressLines.Count > 0 || Phone is not null || Email is not null || HoursLines.Count > 0;
}

/// <summary>Visitor-facing words of the map; the defaults are English (Translation › Umbfy.Forms in the backoffice).</summary>
public sealed record MapTexts(
    string ShowMap = "Show map",
    string Notice = "The map loads from {0} when you choose to show it.",
    string OpenIn = "Open in {0}",
    string Directions = "Get directions",
    string OpeningHours = "Opening hours");

/// <summary>
/// Safe Embed (0.97): <see cref="Source"/> is the policy's verdict on what the editor pasted. A rejected source renders
/// nothing for visitors and an explanation in preview (<see cref="Preview"/>).
/// </summary>
public sealed record EmbedContent(
    string Heading,
    EmbedSource Source,
    string FrameTitle,
    string? Eyebrow = null,
    string? Description = null,
    string Size = "16-9",
    string Load = "click",
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    EmbedTexts? Texts = null,
    bool Preview = false);

/// <summary>Visitor-facing words of the Safe Embed placeholder (Translation › Umbfy.Forms).</summary>
public sealed record EmbedTexts(
    string Show = "Show content",
    string Notice = "This content loads from {0} when you choose to show it.",
    string OpenIn = "Open in a new tab");

/// <summary>
/// HTML Embed (0.101): an editor's HTML and scripts (weather, review, booking widgets) in a sandboxed frame with an
/// opaque origin. <see cref="Blocked"/> holds why nothing is shown (preview only).
/// </summary>
public sealed record HtmlEmbedContent(
    string Heading,
    string? Html,
    string FrameTitle,
    IReadOnlyList<string> Hosts,
    string? Eyebrow = null,
    string? Description = null,
    string Size = "auto",
    string Load = "click",
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    EmbedTexts? Texts = null,
    bool Preview = false,
    string? Blocked = null);

/// <summary>A page in the Site Map block and the listed pages below it.</summary>
public sealed record SiteMapLink(string Title, string Url, string? Description, IReadOnlyList<SiteMapLink> Children);

/// <summary>
/// Site Map (0.102): the website's pages as a nested list for visitors (an HTML sitemap). Which pages are listed is
/// decided by the same rules as <c>/sitemap.xml</c>, with each page's own "Hide From Site Map Page" switch.
/// </summary>
public sealed record SiteMapContent(
    string Heading,
    IReadOnlyList<SiteMapLink> Pages,
    string? Eyebrow = null,
    string? Description = null,
    bool ShowDescriptions = false,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    bool Preview = false);

/// <summary>Code Block (0.97): code shown as text (escaped, never run) with a copy button.</summary>
public sealed record CodeContent(
    string Heading,
    IReadOnlyList<string> Lines,
    string Language = "plain",
    string? Eyebrow = null,
    string? Description = null,
    string? FileName = null,
    bool LineNumbers = false,
    bool Wrap = false,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    CodeTexts? Texts = null);

/// <summary>Visitor-facing words of the Code Block (Translation › Umbfy.Forms).</summary>
public sealed record CodeTexts(string Copy = "Copy", string Copied = "Copied");

public sealed record CountdownContent(
    string Heading,
    DateTimeOffset TargetUtc,
    string? Eyebrow = null,
    string? Description = null,
    string? ExpiredMessage = null,
    string DaysLabel = "Days",
    string HoursLabel = "Hours",
    string MinutesLabel = "Minutes",
    string SecondsLabel = "Seconds",
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null,
    string Units = "all",
    string WhenEnded = "message");

public sealed record ScheduleContent(
    string Heading,
    IReadOnlyList<ScheduleSession> Sessions,
    string? Eyebrow = null,
    string? Description = null,
    int HeadingLevel = 2,
    UmbfyButtonGroup? Buttons = null);

public sealed record CaseStudyContent(
    string Heading,
    IReadOnlyList<CaseStudyItem> Items,
    string? Eyebrow = null,
    string? Description = null,
    int HeadingLevel = 2,
    int Columns = 3,
    UmbfyButtonGroup? Buttons = null);

/// <summary>Only the selected identity and display chrome; never a form definition or record.</summary>
public sealed record InqivoFormContent(
    Guid FormId,
    string Instance,
    string Heading,
    string? Eyebrow,
    string? Description,
    int HeadingLevel = 2,
    bool Preview = false);

public sealed record MarketingAppearanceSettings(
    string VariantId,
    ComponentAppearanceSettings Appearance,
    int Columns = 3,
    string Gap = "medium",
    bool EqualHeight = true,
    string TextAlignment = "start");

public sealed record MarketingRenderModel<TContent>(
    TContent Content,
    string VariantId,
    string ThemeScopeAttribute,
    string CssClasses,
    string? StylesheetUrl = null,
    bool Rtl = false,
    string? InlineStyle = null,
    string? AnchorId = null,
    string? InstanceId = null,
    UmbfyTextStyle? HeadingStyle = null,
    UmbfyTextStyle? LeadStyle = null,
    // Full Heading composition (eyebrow, weight, line). Preferred over string fields on content.
    HeadingValue? Heading = null,
    // 0.104 (#435): the intro's own switch. Default true — before the flag existed the intro always showed, and a
    // block whose element has no showIntro property reads the same default.
    bool ShowIntro = true,
    // 0.104 (#435): the optional closing block. Null on a block without the Outro composition.
    OutroValue? Outro = null);
