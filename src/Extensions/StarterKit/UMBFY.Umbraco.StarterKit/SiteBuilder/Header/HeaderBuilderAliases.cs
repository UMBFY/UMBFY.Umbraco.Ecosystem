namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Header;

/// <summary>
/// Header Builder (SK-08.7): a header built from rows of blocks in a dedicated Block Grid ("UMBFY - Header
/// Layout"). Each row has start, centre and end zones. Keys are fixed and never reused; aliases are part of the
/// stored content.
/// </summary>
public static class HeaderBuilderAliases
{
    /// <summary>The Header Layout property on Site Settings › Header &amp; Menu and on Header nodes.</summary>
    public const string HeaderLayout = "headerLayout";

    /// <summary>The Layout Preview above it (SK-08.8): stores nothing.</summary>
    public const string HeaderLayoutPreview = "headerLayoutPreview";

    // Rows: one block type with three zones.
    public const string Row = "umbfyHeaderRow";
    public const string RowSettings = "umbfyHeaderRowSettings";
    public const string ZoneStart = "start";
    public const string ZoneCenter = "center";
    public const string ZoneEnd = "end";

    // Items placed in a row's zones.
    public const string Logo = "umbfyHeaderLogo";
    public const string Menu = "umbfyHeaderMenu";
    public const string Links = "umbfyHeaderLinks";
    public const string Buttons = "umbfyHeaderButtons";
    public const string Contact = "umbfyHeaderContact";
    public const string Social = "umbfyHeaderSocial";
    public const string Text = "umbfyHeaderText";
    public const string Search = "umbfyHeaderSearch";
    public const string Languages = "umbfyHeaderLanguages";
    public const string ItemSettings = "umbfyHeaderItemSettings";

    // Row settings
    public const string Shape = "shape";
    public const string Height = "height";
    public const string Edge = "edge";

    // Item settings
    public const string InPhoneMenu = "inPhoneMenu";

    public static IReadOnlyList<string> Zones { get; } = [ZoneStart, ZoneCenter, ZoneEnd];

    /// <summary>Every item block (not the row).</summary>
    public static IReadOnlyList<string> Items { get; } = [Logo, Menu, Links, Buttons, Contact, Social, Text, Search, Languages];

    public static readonly Guid HeaderLayoutDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000001");

    public static readonly Guid RowKey = Guid.Parse("a1000001-6667-4000-8000-000000000010");
    public static readonly Guid RowSettingsKey = Guid.Parse("a1000001-6667-4000-8000-000000000011");
    public static readonly Guid ZoneStartAreaKey = Guid.Parse("a1000001-6667-4000-8000-000000000020");
    public static readonly Guid ZoneCenterAreaKey = Guid.Parse("a1000001-6667-4000-8000-000000000021");
    public static readonly Guid ZoneEndAreaKey = Guid.Parse("a1000001-6667-4000-8000-000000000022");

    public static readonly Guid LogoKey = Guid.Parse("a1000001-6667-4000-8000-000000000030");
    public static readonly Guid MenuKey = Guid.Parse("a1000001-6667-4000-8000-000000000031");
    public static readonly Guid LinksKey = Guid.Parse("a1000001-6667-4000-8000-000000000032");
    public static readonly Guid ButtonsKey = Guid.Parse("a1000001-6667-4000-8000-000000000033");
    public static readonly Guid ContactKey = Guid.Parse("a1000001-6667-4000-8000-000000000034");
    public static readonly Guid SocialKey = Guid.Parse("a1000001-6667-4000-8000-000000000035");
    public static readonly Guid TextKey = Guid.Parse("a1000001-6667-4000-8000-000000000036");
    public static readonly Guid SearchKey = Guid.Parse("a1000001-6667-4000-8000-000000000037");
    public static readonly Guid LanguagesKey = Guid.Parse("a1000001-6667-4000-8000-000000000038");
    public static readonly Guid ItemSettingsKey = Guid.Parse("a1000001-6667-4000-8000-000000000040");

    public static readonly Guid GroupRowsKey = Guid.Parse("a1000001-6667-4000-8000-000000000050");
    public static readonly Guid GroupItemsKey = Guid.Parse("a1000001-6667-4000-8000-000000000051");

    public static readonly Guid ShapeDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000060");
    public static readonly Guid HeightDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000061");
    public static readonly Guid EdgeDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000062");
    public static readonly Guid LogoSizeDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000063");
    public static readonly Guid TextStyleDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000064");
    public static readonly Guid SocialStyleDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000065");
    public static readonly Guid SearchStyleDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000066");
    public static readonly Guid LanguageStyleDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000067");
    public static readonly Guid LanguageLabelDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000068");
    public static readonly Guid HeaderLayoutPreviewDataTypeKey = Guid.Parse("a1000001-6667-4000-8000-000000000070");
}
