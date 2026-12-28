using UMBFY.Umbraco.StarterKit.PropertyEditors;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Stable reusable Data Type definitions for Starter Kit schema architecture.
/// </summary>
public static class StarterKitDataTypeCatalog
{
    public const string BlockListUiAlias = "Umb.PropertyEditorUi.BlockList";
    public const string BlockGridUiAlias = "Umb.PropertyEditorUi.BlockGrid";
    public const string DropdownUiAlias = "Umb.PropertyEditorUi.Dropdown";
    public const string MediaPickerUiAlias = "Umb.PropertyEditorUi.MediaPicker";
    public const string MultiUrlPickerUiAlias = "Umb.PropertyEditorUi.MultiUrlPicker";
    public const string ToggleUiAlias = "Umb.PropertyEditorUi.Toggle";
    public const string TextBoxUiAlias = "Umb.PropertyEditorUi.TextBox";
    public const string TextAreaUiAlias = "Umb.PropertyEditorUi.TextArea";
    public const string IntegerUiAlias = "Umb.PropertyEditorUi.Integer";
    public const string DecimalUiAlias = "Umb.PropertyEditorUi.Decimal";
    /// <summary>UI for <c>Umbraco.MultiNodeTreePicker</c> (value is a list).</summary>
    public const string ContentPickerUiAlias = "Umb.PropertyEditorUi.ContentPicker";

    /// <summary>UI for <c>Umbraco.ContentPicker</c> (single document).</summary>
    public const string DocumentPickerUiAlias = "Umb.PropertyEditorUi.DocumentPicker";
    public const string RichTextUiAlias = "Umb.PropertyEditorUi.Tiptap";

    /// <summary>
    /// 0.105: the editor's toolbar for <see cref="RichTextKey"/> (it shipped with none). Source view is included:
    /// whatever HTML is typed there is still sanitised on render (<c>RichText.Sanitize</c>: no scripts, iframes,
    /// event handlers or script URLs). Font family, size and colours are left out so text follows the theme, and
    /// Embed is left out because the sanitiser removes its iframe. Aliases are the same on Umbraco 17 and 18.
    /// </summary>
    public static readonly string[] RichTextExtensions =
    [
        "Umb.Tiptap.RichTextEssentials", "Umb.Tiptap.Anchor", "Umb.Tiptap.Blockquote", "Umb.Tiptap.Bold",
        "Umb.Tiptap.BulletList", "Umb.Tiptap.Figure", "Umb.Tiptap.Heading", "Umb.Tiptap.HorizontalRule",
        "Umb.Tiptap.Image", "Umb.Tiptap.Italic", "Umb.Tiptap.Link", "Umb.Tiptap.MediaUpload", "Umb.Tiptap.OrderedList",
        "Umb.Tiptap.Strike", "Umb.Tiptap.Subscript", "Umb.Tiptap.Superscript", "Umb.Tiptap.Table",
        "Umb.Tiptap.TextAlign", "Umb.Tiptap.TrailingNode", "Umb.Tiptap.Underline", "Umb.Tiptap.WordCount",
    ];

    /// <summary>One row of groups; each group is a cluster of buttons.</summary>
    public static readonly string[][][] RichTextToolbar =
    [
        [
            ["Umb.Tiptap.Toolbar.SourceEditor", "Umb.Tiptap.Toolbar.Undo", "Umb.Tiptap.Toolbar.Redo"],
            ["Umb.Tiptap.Toolbar.Heading2", "Umb.Tiptap.Toolbar.Heading3", "Umb.Tiptap.Toolbar.Heading4"],
            [
                "Umb.Tiptap.Toolbar.Bold", "Umb.Tiptap.Toolbar.Italic", "Umb.Tiptap.Toolbar.Underline",
                "Umb.Tiptap.Toolbar.Strike", "Umb.Tiptap.Toolbar.Subscript", "Umb.Tiptap.Toolbar.Superscript",
            ],
            ["Umb.Tiptap.Toolbar.TextAlignLeft", "Umb.Tiptap.Toolbar.TextAlignCenter", "Umb.Tiptap.Toolbar.TextAlignRight"],
            ["Umb.Tiptap.Toolbar.BulletList", "Umb.Tiptap.Toolbar.OrderedList", "Umb.Tiptap.Toolbar.Blockquote", "Umb.Tiptap.Toolbar.HorizontalRule"],
            ["Umb.Tiptap.Toolbar.Link", "Umb.Tiptap.Toolbar.Unlink", "Umb.Tiptap.Toolbar.Anchor"],
            ["Umb.Tiptap.Toolbar.MediaPicker", "Umb.Tiptap.Toolbar.Table", "Umb.Tiptap.Toolbar.CharacterMap"],
            ["Umb.Tiptap.Toolbar.ClearFormatting"],
        ],
    ];

    public static readonly string[][] RichTextStatusbar = [["Umb.Tiptap.Statusbar.ElementPath"], ["Umb.Tiptap.Statusbar.WordCount"]];

    public const string HeadingLevelName = "UMBFY - Heading Level";
    public const string RichTextName = "UMBFY - Rich Text";
    public const string DescriptionName = "UMBFY - Description";
    public const string HeroHeightName = "UMBFY - Hero Height";
    public const string ButtonSizeName = "UMBFY - Button Size";
    public const string ButtonShapeName = "UMBFY - Button Shape";
    public const string IconPositionName = "UMBFY - Icon Position";
    public const string AlignmentName = "UMBFY - Alignment";
    public const string ContainerWidthName = "UMBFY - Container Width";

    public const string SingleImageName = "UMBFY - Single Image";
    public const string MultipleImagesName = "UMBFY - Multiple Images";
    /// <summary>Reserved name; never provisioned (backgrounds use the Background editor).</summary>
    public const string BackgroundMediaName = "UMBFY - Background Media";
    public const string LogoMediaName = "UMBFY - Logo Media";

    public const string SingleLinkName = "UMBFY - Single Link";
    public const string ButtonGroupName = "UMBFY - Button Group";
    public const string NavigationLinkListName = "UMBFY - Navigation Link List";
    /// <summary>Reserved name; never provisioned (social links use <see cref="SocialLinksName"/>).</summary>
    public const string SocialLinkListName = "UMBFY - Social Link List";

    public const string PageSectionsName = "UMBFY Starter Kit Block Grid";

    public const string ThemeSelectorName = "UMBFY - Theme Selector";
    public const string ColorTokenPickerName = "UMBFY - Color Token Picker";
    public const string TypographyPickerName = "UMBFY - Typography Picker";
    public const string HeadingEditorName = "UMBFY - Heading Editor";
    public const string MediaSourceName = "UMBFY - Media Source";
    public const string BackgroundEditorName = "UMBFY - Background Editor";
    public const string ButtonStylePickerName = "UMBFY - Button Style Picker";
    /// <summary>0.104: the block-level picker for the theme's section styles (not the retired 0.69 picker).</summary>
    public const string SectionStyleName = "UMBFY - Section Style";
    public const string SpacingPickerName = "UMBFY - Spacing Picker";
    public const string LayoutPickerName = "UMBFY - Layout Picker";
    public const string SectionAppearanceName = "UMBFY - Section Appearance";
    public const string ResponsiveSettingsName = "UMBFY - Responsive Settings";
    public const string TrackingSettingsName = "UMBFY - Tracking Settings";

    public const string FeatureItemsName = "UMBFY - Feature Items";
    public const string CardItemsName = "UMBFY - Card Items";
    public const string FaqItemsName = "UMBFY - FAQ Items";
    public const string TestimonialItemsName = "UMBFY - Testimonial Items";
    public const string StatisticItemsName = "UMBFY - Statistic Items";
    public const string LogoItemsName = "UMBFY - Logo Items";
    public const string PricingPlansName = "UMBFY - Pricing Plans";
    public const string GalleryItemsName = "UMBFY - Gallery Items";
    public const string TabItemsName = "UMBFY - Tab Items";
    public const string TeamMembersName = "UMBFY - Team Members";
    public const string StepItemsName = "UMBFY - Step Items";
    public const string ScheduleSessionsName = "UMBFY - Schedule Sessions";
    public const string CaseStudyItemsName = "UMBFY - Case Study Items";
    public const string SocialLinksName = "UMBFY - Social Links";
    public const string RelatedContentPickerName = "UMBFY - Related Content Picker";
    public const string TrueFalseName = "UMBFY - True/False";
    public const string IntegerName = "UMBFY - Integer";
    public const string DecimalName = "UMBFY - Decimal";

    // 4444 series data type keys
    public static readonly Guid HeadingLevelKey = Guid.Parse("a1000001-4444-4000-8000-000000000001");
    public static readonly Guid RichTextKey = Guid.Parse("a1000001-4444-4000-8000-000000000002");
    public static readonly Guid DescriptionKey = Guid.Parse("a1000001-4444-4000-8000-000000000003");
    // Retired (0.69 no longer creates them): kept so RetiredSchema can delete them on upgraded sites.
    public static readonly Guid ComponentVariantKey = Guid.Parse("a1000001-4444-4000-8000-000000000004");
    public static readonly Guid HeroVariantKey = Guid.Parse("a1000001-4444-4000-8000-000000000005");
    public static readonly Guid HeroHeightKey = Guid.Parse("a1000001-4444-4000-8000-00000000005d");
    public static readonly Guid ButtonSizeKey = Guid.Parse("a1000001-4444-4000-8000-000000000006");
    public static readonly Guid ButtonShapeKey = Guid.Parse("a1000001-4444-4000-8000-000000000007");
    public static readonly Guid IconPositionKey = Guid.Parse("a1000001-4444-4000-8000-000000000008");
    public static readonly Guid AlignmentKey = Guid.Parse("a1000001-4444-4000-8000-000000000009");
    public static readonly Guid ContainerWidthKey = Guid.Parse("a1000001-4444-4000-8000-00000000000a");

    public static readonly Guid SingleImageKey = Guid.Parse("a1000001-4444-4000-8000-000000000011");
    public static readonly Guid MultipleImagesKey = Guid.Parse("a1000001-4444-4000-8000-000000000012");
    public static readonly Guid BackgroundMediaKey = Guid.Parse("a1000001-4444-4000-8000-000000000013");
    public static readonly Guid LogoMediaKey = Guid.Parse("a1000001-4444-4000-8000-000000000014");

    public static readonly Guid SingleLinkKey = Guid.Parse("a1000001-4444-4000-8000-000000000021");
    public static readonly Guid NavigationLinkListKey = Guid.Parse("a1000001-4444-4000-8000-000000000022");
    public static readonly Guid SocialLinkListKey = Guid.Parse("a1000001-4444-4000-8000-000000000023");

    public static readonly Guid ThemeSelectorKey = Guid.Parse("a1000001-4444-4000-8000-000000000031");
    public static readonly Guid ColorTokenPickerKey = Guid.Parse("a1000001-4444-4000-8000-000000000032");
    public static readonly Guid TypographyPickerKey = Guid.Parse("a1000001-4444-4000-8000-000000000033");
    public static readonly Guid HeadingEditorKey = Guid.Parse("a1000001-4444-4000-8000-00000000003b");
    public static readonly Guid MediaSourceKey = Guid.Parse("a1000001-4444-4000-8000-00000000003c");
    public static readonly Guid BackgroundEditorKey = Guid.Parse("a1000001-4444-4000-8000-000000000034");
    public static readonly Guid ButtonStylePickerKey = Guid.Parse("a1000001-4444-4000-8000-000000000035");
    public static readonly Guid ContentStylePickerKey = Guid.Parse("a1000001-4444-4000-8000-00000000003d");
    public static readonly Guid SectionStylePickerKey = Guid.Parse("a1000001-4444-4000-8000-00000000003e");
    public static readonly Guid SpacingPickerKey = Guid.Parse("a1000001-4444-4000-8000-000000000036");
    public static readonly Guid LayoutPickerKey = Guid.Parse("a1000001-4444-4000-8000-000000000037");
    public static readonly Guid SectionAppearanceKey = Guid.Parse("a1000001-4444-4000-8000-000000000038");
    public static readonly Guid ResponsiveSettingsKey = Guid.Parse("a1000001-4444-4000-8000-000000000039");
    public static readonly Guid TrackingSettingsKey = Guid.Parse("a1000001-4444-4000-8000-00000000003a");

    /// <summary>
    /// 0.104: block-level Section Style picker. A new key: <c>…3e</c> (the 0.69 Section Style Picker) is retired
    /// and would be deleted again by <see cref="StarterKitSchemaRetirement"/>.
    /// </summary>
    public static readonly Guid SectionStyleKey = Guid.Parse("a1000001-4444-4000-8000-000000000053");

    public static readonly Guid FeatureItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000041");
    public static readonly Guid CardItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000042");
    public static readonly Guid FaqItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000043");
    public static readonly Guid TestimonialItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000044");
    public static readonly Guid StatisticItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000045");
    public static readonly Guid LogoItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000046");
    public static readonly Guid PricingPlansKey = Guid.Parse("a1000001-4444-4000-8000-000000000047");
    public static readonly Guid GalleryItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000048");
    public static readonly Guid TabItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000049");
    public static readonly Guid TeamMembersKey = Guid.Parse("a1000001-4444-4000-8000-00000000004f");
    public static readonly Guid StepItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000050");
    public static readonly Guid ScheduleSessionsKey = Guid.Parse("a1000001-4444-4000-8000-000000000051");
    public static readonly Guid CaseStudyItemsKey = Guid.Parse("a1000001-4444-4000-8000-000000000052");
    public static readonly Guid SocialLinksKey = Guid.Parse("a1000001-4444-4000-8000-00000000004a");
    public static readonly Guid RelatedContentPickerKey = Guid.Parse("a1000001-4444-4000-8000-00000000004b");
    public static readonly Guid TrueFalseKey = Guid.Parse("a1000001-4444-4000-8000-00000000004c");
    public static readonly Guid IntegerKey = Guid.Parse("a1000001-4444-4000-8000-00000000004d");
    public static readonly Guid DecimalKey = Guid.Parse("a1000001-4444-4000-8000-00000000004e");

    /// <summary>
    /// Data types every install has. Component Variant, Hero Variant, Alignment, Section Appearance and Color Token
    /// Picker are no longer installed (each component has its own Style picker); upgraded sites remove them once
    /// unused (<see cref="RetiredSchema.DataTypes"/>).
    /// </summary>
    public static IReadOnlyList<(string Name, Guid Key)> AllNamedKeys { get; } =
    [
        (HeadingLevelName, HeadingLevelKey),
        (RichTextName, RichTextKey),
        (DescriptionName, DescriptionKey),
        (ButtonSizeName, ButtonSizeKey),
        (ButtonShapeName, ButtonShapeKey),
        (IconPositionName, IconPositionKey),
        (HeroHeightName, HeroHeightKey),
        (ContainerWidthName, ContainerWidthKey),
        (SingleImageName, SingleImageKey),
        (MultipleImagesName, MultipleImagesKey),
        (LogoMediaName, LogoMediaKey),
        (SingleLinkName, SingleLinkKey),
        (ButtonGroupName, ComponentSchemaAliases.ButtonGroupDataTypeKey),
        (NavigationLinkListName, NavigationLinkListKey),
        (PageSectionsName, ComponentSchemaAliases.DemoBlockGridDataTypeKey),
        (ThemeSelectorName, ThemeSelectorKey),
        (TypographyPickerName, TypographyPickerKey),
        (HeadingEditorName, HeadingEditorKey),
        (MediaSourceName, MediaSourceKey),
        (BackgroundEditorName, BackgroundEditorKey),
        (ButtonStylePickerName, ButtonStylePickerKey),
        (SectionStyleName, SectionStyleKey),
        (SpacingPickerName, SpacingPickerKey),
        (LayoutPickerName, LayoutPickerKey),
        (ResponsiveSettingsName, ResponsiveSettingsKey),
        (TrackingSettingsName, TrackingSettingsKey),
        (FeatureItemsName, FeatureItemsKey),
        (CardItemsName, CardItemsKey),
        (FaqItemsName, FaqItemsKey),
        (TestimonialItemsName, TestimonialItemsKey),
        (StatisticItemsName, StatisticItemsKey),
        (LogoItemsName, LogoItemsKey),
        (PricingPlansName, PricingPlansKey),
        (GalleryItemsName, GalleryItemsKey),
        (TabItemsName, TabItemsKey),
        (TeamMembersName, TeamMembersKey),
        (StepItemsName, StepItemsKey),
        (ScheduleSessionsName, ScheduleSessionsKey),
        (CaseStudyItemsName, CaseStudyItemsKey),
        (SocialLinksName, SocialLinksKey),
        (RelatedContentPickerName, RelatedContentPickerKey),
        (TrueFalseName, TrueFalseKey),
        (IntegerName, IntegerKey),
        (DecimalName, DecimalKey),
    ];

    public static IReadOnlyDictionary<string, string> UmbFyEditorUiByDataTypeName { get; } =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [ThemeSelectorName] = PropertyEditorCatalog.ThemeSelector,
            [ColorTokenPickerName] = PropertyEditorCatalog.ColorTokenPicker,
            [TypographyPickerName] = PropertyEditorCatalog.TypographyPicker,
            [HeadingEditorName] = PropertyEditorCatalog.HeadingEditor,
            [MediaSourceName] = PropertyEditorCatalog.MediaSource,
            [BackgroundEditorName] = PropertyEditorCatalog.BackgroundEditor,
            [ButtonStylePickerName] = PropertyEditorCatalog.ButtonStylePicker,
            [SectionStyleName] = PropertyEditorCatalog.SectionStylePicker,
            [SpacingPickerName] = PropertyEditorCatalog.SpacingPicker,
            [LayoutPickerName] = PropertyEditorCatalog.LayoutPicker,
            [ResponsiveSettingsName] = PropertyEditorCatalog.ResponsiveEditor,
            [TrackingSettingsName] = PropertyEditorCatalog.TrackingSettings,
        };

    public static IReadOnlyList<string> HeadingLevelItems { get; } = ["h1", "h2", "h3", "h4", "h5", "h6", "p"];
    /// <summary>Stored values for Hero Height (Layout). Labels are set on the property description.</summary>
    public static IReadOnlyList<string> HeroHeightItems { get; } =
        ["small", "medium", "large", "viewport"];
    public static IReadOnlyList<string> ButtonSizeItems { get; } = ["small", "medium", "large"];
    public static IReadOnlyList<string> ButtonShapeItems { get; } = ["rounded", "pill", "square"];
    public static IReadOnlyList<string> IconPositionItems { get; } = ["none", "start", "end"];
    public static IReadOnlyList<string> AlignmentItems { get; } = ["start", "center", "end"];
    public static IReadOnlyList<string> ContainerWidthItems { get; } =
        ["narrow", "default", "wide", "full"];
}
