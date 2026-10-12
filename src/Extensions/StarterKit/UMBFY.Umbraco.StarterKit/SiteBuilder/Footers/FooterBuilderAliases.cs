namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Footers;

/// <summary>
/// Footer Builder (SK-08.6): a footer built from rows of blocks in a dedicated Block Grid
/// ("UMBFY - Footer Layout"). Keys are fixed and never reused; aliases are part of the stored content.
/// </summary>
public static class FooterBuilderAliases
{
    /// <summary>The Footer Layout property on Site Settings › Footer and on Footer nodes.</summary>
    public const string FooterLayout = "footerLayout";

    /// <summary>The Layout Preview above it (SK-08.8): stores nothing.</summary>
    public const string FooterLayoutPreview = "footerLayoutPreview";

    // Rows: one block type with four column areas. Empty columns are left out when rendering.
    public const string Row = "umbfyFooterRow";
    public const string RowSettings = "umbfyFooterRowSettings";
    public const string Column1 = "column1";
    public const string Column2 = "column2";
    public const string Column3 = "column3";
    public const string Column4 = "column4";

    // Items placed in a row's columns.
    public const string Brand = "umbfyFooterBrand";
    public const string Links = "umbfyFooterLinks";
    public const string Contact = "umbfyFooterContact";
    public const string Social = "umbfyFooterSocial";
    public const string Text = "umbfyFooterText";
    public const string Buttons = "umbfyFooterButtons";
    public const string Image = "umbfyFooterImage";
    public const string Legal = "umbfyFooterLegal";
    public const string ItemSettings = "umbfyFooterItemSettings";

    // Row settings
    public const string ColumnWidths = "columnWidths";
    public const string VerticalAlign = "verticalAlign";
    public const string PhoneLayout = "phoneLayout";
    public const string Divider = "divider";

    // Item settings
    public const string Align = "align";

    public static IReadOnlyList<string> ColumnAreas { get; } = [Column1, Column2, Column3, Column4];

    /// <summary>Every item block (not the row).</summary>
    public static IReadOnlyList<string> Items { get; } = [Brand, Links, Contact, Social, Text, Buttons, Image, Legal];

    public static readonly Guid FooterLayoutDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000001");

    public static readonly Guid RowKey = Guid.Parse("a1000001-6666-4000-8000-000000000010");
    public static readonly Guid RowSettingsKey = Guid.Parse("a1000001-6666-4000-8000-000000000011");
    public static readonly Guid Column1AreaKey = Guid.Parse("a1000001-6666-4000-8000-000000000020");
    public static readonly Guid Column2AreaKey = Guid.Parse("a1000001-6666-4000-8000-000000000021");
    public static readonly Guid Column3AreaKey = Guid.Parse("a1000001-6666-4000-8000-000000000022");
    public static readonly Guid Column4AreaKey = Guid.Parse("a1000001-6666-4000-8000-000000000023");

    public static readonly Guid BrandKey = Guid.Parse("a1000001-6666-4000-8000-000000000030");
    public static readonly Guid LinksKey = Guid.Parse("a1000001-6666-4000-8000-000000000031");
    public static readonly Guid ContactKey = Guid.Parse("a1000001-6666-4000-8000-000000000032");
    public static readonly Guid SocialKey = Guid.Parse("a1000001-6666-4000-8000-000000000033");
    public static readonly Guid TextKey = Guid.Parse("a1000001-6666-4000-8000-000000000034");
    public static readonly Guid ButtonsKey = Guid.Parse("a1000001-6666-4000-8000-000000000035");
    public static readonly Guid ImageKey = Guid.Parse("a1000001-6666-4000-8000-000000000036");
    public static readonly Guid LegalKey = Guid.Parse("a1000001-6666-4000-8000-000000000037");
    public static readonly Guid ItemSettingsKey = Guid.Parse("a1000001-6666-4000-8000-000000000040");

    public static readonly Guid GroupRowsKey = Guid.Parse("a1000001-6666-4000-8000-000000000050");
    public static readonly Guid GroupItemsKey = Guid.Parse("a1000001-6666-4000-8000-000000000051");

    public static readonly Guid ColumnWidthsDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000060");
    public static readonly Guid PhoneLayoutDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000061");
    public static readonly Guid ContactStyleDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000062");
    public static readonly Guid SocialStyleDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000063");
    public static readonly Guid ItemAlignDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000064");
    public static readonly Guid LinksLayoutDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000065");
    public static readonly Guid ImageSizeDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000066");
    public static readonly Guid TextStyleDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000067");
    public static readonly Guid FooterLayoutPreviewDataTypeKey = Guid.Parse("a1000001-6666-4000-8000-000000000070");
}
