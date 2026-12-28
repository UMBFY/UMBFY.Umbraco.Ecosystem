using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;

namespace UMBFY.Umbraco.StarterKit.Components.Marketing;

/// <summary>Shared feature / icon-list item (SK-07). SK-08.13: optional per-item appearance.</summary>
public sealed record FeatureItem(
    string Title,
    string? Description = null,
    string? IconKey = null,
    UmbfyLinkInput? Link = null,
    string? Badge = null,
    int SortOrder = 0,
    CardAppearance? Appearance = null);

/// <summary>Reusable card item — manual curation or published-content projection.</summary>
public sealed record CardItem(
    string Title,
    string? Description = null,
    string? Eyebrow = null,
    string? Badge = null,
    string? ImageUrl = null,
    string? ImageAlt = null,
    UmbfyLinkInput? Link = null,
    UmbfyButtonGroup? Buttons = null,
    Guid? ContentKey = null,
    int SortOrder = 0,
    string? IconKey = null,
    CardAppearance? Appearance = null,
    DateTime? Date = null);

/// <summary>
/// SK-08.12: how one card looks, from its own settings (card type, colour scheme or image background, Design &amp;
/// Motion, title/text style, image ratio and position, spans). Null on a card without settings: it follows the grid.
/// </summary>
/// <param name="Classes">Classes for the card element (scheme, panel, type, media placement…).</param>
/// <param name="Style">Inline style for values that cannot be classes (background image, spans).</param>
/// <param name="Title">Element and look of the title (null keeps h3).</param>
/// <param name="Text">Element and look of the description (null keeps p).</param>
/// <param name="Type">0.76: the card type picked (icon, image, background-image…); null: the grid's style decides.</param>
public sealed record CardAppearance(
    string? Classes = null,
    string? Style = null,
    UmbfyTextStyle? Title = null,
    UmbfyTextStyle? Text = null,
    string? Type = null);

/// <summary>Testimonial quote item. SK-08.13: optional per-item appearance.</summary>
public sealed record TestimonialItem(
    string Quote,
    string AuthorName,
    string? Role = null,
    string? Organization = null,
    string? AvatarUrl = null,
    string? LogoUrl = null,
    int? Rating = null,
    string? SourceUrl = null,
    int SortOrder = 0,
    CardAppearance? Appearance = null);

/// <summary>FAQ question/answer.</summary>
public sealed record FaqItem(
    string Question,
    string AnswerHtml,
    string? AnchorId = null,
    bool InitiallyOpen = false,
    int SortOrder = 0,
    string? IconKey = null);

/// <summary>Logo cloud entry.</summary>
public sealed record LogoItem(
    string BrandName,
    string? LogoUrl = null,
    string? AltText = null,
    UmbfyLinkInput? Link = null,
    int SortOrder = 0,
    int? Width = null,
    int? Height = null);

/// <summary>Statistic / counter item. SK-08.13: optional per-item appearance.</summary>
public sealed record StatisticItem(
    decimal Value,
    string Label,
    string? Prefix = null,
    string? Suffix = null,
    string? Description = null,
    string? IconKey = null,
    string? DisplayText = null,
    int SortOrder = 0,
    CardAppearance? Appearance = null);

/// <summary>Pricing plan feature bullet.</summary>
public sealed record PricingFeature(string Text, bool Included = true, int SortOrder = 0);

/// <summary>Pricing plan. SK-08.13: optional per-plan appearance.</summary>
public sealed record PricingPlan(
    string Name,
    decimal? Price,
    string CurrencyCode = "USD",
    string? BillingPeriod = null,
    string? Description = null,
    string? DisplayPriceText = null,
    bool Highlighted = false,
    string? Badge = null,
    IReadOnlyList<PricingFeature>? Features = null,
    UmbfyButtonGroup? Buttons = null,
    int SortOrder = 0,
    CardAppearance? Appearance = null,
    decimal? YearlyPrice = null,
    string? YearlyBillingPeriod = null)
{
    /// <summary>The plan has its own price when the visitor picks yearly billing (0.85).</summary>
    public bool HasYearlyPrice => YearlyPrice is not null && string.IsNullOrWhiteSpace(DisplayPriceText);
}

/// <summary>Gallery media item.</summary>
public sealed record GalleryItem(
    string ImageUrl,
    string? AltText = null,
    string? Caption = null,
    string? ThumbnailUrl = null,
    int SortOrder = 0,
    int? Width = null,
    int? Height = null);

/// <summary>Tab panel item.</summary>
public sealed record TabItem(
    string Label,
    string ContentHtml,
    string? PanelId = null,
    int SortOrder = 0,
    string? IconKey = null,
    string? MediaUrl = null,
    string? MediaAlt = null,
    UmbfyButtonGroup? Buttons = null);

/// <summary>Team member card.</summary>
public sealed record TeamMember(
    string Name,
    string? Role = null,
    string? Bio = null,
    string? PhotoUrl = null,
    string? PhotoAlt = null,
    UmbfyLinkInput? Link = null,
    int SortOrder = 0,
    CardAppearance? Appearance = null,
    IReadOnlyList<UmbfyLinkInput>? SocialLinks = null,
    int? PhotoWidth = null,
    int? PhotoHeight = null);

/// <summary>Process / steps item.</summary>
public sealed record StepItem(
    string Title,
    string? Description = null,
    string? IconKey = null,
    string? StepLabel = null,
    int SortOrder = 0,
    CardAppearance? Appearance = null);

/// <summary>Schedule / agenda session.</summary>
public sealed record ScheduleSession(
    string Title,
    string? Day = null,
    string? Time = null,
    string? Description = null,
    string? Speaker = null,
    string? SpeakerPhotoUrl = null,
    int SortOrder = 0,
    CardAppearance? Appearance = null,
    string? Location = null,
    UmbfyLinkInput? Link = null,
    string? Tag = null);

/// <summary>Case study / portfolio item.</summary>
public sealed record CaseStudyItem(
    string Title,
    string? Summary = null,
    string? Category = null,
    string? Client = null,
    string? ImageUrl = null,
    string? ImageAlt = null,
    UmbfyLinkInput? Link = null,
    int SortOrder = 0,
    CardAppearance? Appearance = null,
    string? Result = null,
    int? ImageWidth = null,
    int? ImageHeight = null);

/// <summary>Bounded related-content data source.</summary>
public enum CardDataSourceMode
{
    Manual = 0,
    PublishedReferences = 1,
}

/// <summary>Video provider allow-list.</summary>
public enum ApprovedVideoProvider
{
    None = 0,
    YouTube = 1,
    Vimeo = 2,
    NativeMedia = 3,
}
