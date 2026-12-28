namespace UMBFY.Umbraco.ContentStudio.Discovery.Models;

/// <summary>
/// How an area's <c>specifiedAllowance</c> was interpreted. Empty JSON allowance is treated as
/// <see cref="Open"/> (any AllowInAreas block). Typed-model fallback without allowance data is
/// <see cref="Unknown"/> — never silently treated as prohibited.
/// </summary>
public static class AreaAllowanceKind
{
    public const string Open = "open";
    public const string Restricted = "restricted";
    public const string Unknown = "unknown";
}

public sealed class BlockEditorProfile
{
    public required Guid DataTypeKey { get; init; }

    public required string DataTypeName { get; init; }

    public required string PropertyEditorAlias { get; init; }

    public required string Kind { get; init; }

    public int? GridColumns { get; init; }

    public int? MinBlocks { get; init; }

    public int? MaxBlocks { get; init; }

    /// <summary>Block List: useInlineEditor when discoverable.</summary>
    public bool? UseInlineEditor { get; init; }

    /// <summary>Block List: useSingleBlockMode when discoverable.</summary>
    public bool? UseSingleBlockMode { get; init; }

    /// <summary>SHA-256 over configuration identity fields used by Component Intelligence fingerprints.</summary>
    public string? ConfigurationFingerprint { get; set; }

    public IReadOnlyList<BlockTypeCapability> Blocks { get; init; } = [];
}

public sealed class BlockTypeCapability
{
    public required Guid ContentElementTypeKey { get; init; }

    public string? ContentElementTypeAlias { get; init; }

    public Guid? SettingsElementTypeKey { get; init; }

    public string? SettingsElementTypeAlias { get; init; }

    public string? Label { get; init; }

    public bool? AllowAtRoot { get; init; }

    public bool? AllowInAreas { get; init; }

    public int? ColumnSpan { get; init; }

    public int? RowSpan { get; init; }

    public int? MinColumnSpan { get; init; }

    public int? MaxColumnSpan { get; init; }

    /// <summary>Exact discrete column-span options from configuration when discoverable.</summary>
    public IReadOnlyList<int> ColumnSpanOptions { get; init; } = [];

    /// <summary>
    /// True when <c>columnSpanOptions</c> was present but could not be fully parsed.
    /// Unknown layout must not become permissive defaults during planning/composition.
    /// </summary>
    public bool ColumnSpanOptionsUnknown { get; init; }

    /// <summary>Block Grid rowMinSpan when discoverable.</summary>
    public int? RowMinSpan { get; init; }

    /// <summary>Block Grid rowMaxSpan when discoverable.</summary>
    public int? RowMaxSpan { get; init; }

    /// <summary>Block Grid: columns available inside this block's areas when discoverable.</summary>
    public int? AreaGridColumns { get; init; }

    public IReadOnlyList<BlockAreaCapability> Areas { get; init; } = [];
}

public sealed class BlockAreaCapability
{
    public required Guid Key { get; init; }

    public required string Alias { get; init; }

    /// <summary>Editor create label when discoverable from Block Grid area configuration.</summary>
    public string? CreateLabel { get; init; }

    public int? Min { get; init; }

    public int? Max { get; init; }

    public int? ColumnSpan { get; init; }

    public int? RowSpan { get; init; }

    public int? MinColumnSpan { get; init; }

    public int? MaxColumnSpan { get; init; }

    /// <summary><see cref="AreaAllowanceKind"/> value.</summary>
    public required string AllowanceKind { get; init; }

    public IReadOnlyList<Guid> AllowedElementTypeKeys { get; init; } = [];

    public IReadOnlyList<string> AllowedElementTypeAliases { get; init; } = [];

    /// <summary>Per-element restricted allowance constraints when discoverable.</summary>
    public IReadOnlyList<BlockAreaElementAllowance> ElementAllowances { get; init; } = [];
}

/// <summary>One <c>specifiedAllowance</c> entry with optional min/max counts.</summary>
public sealed class BlockAreaElementAllowance
{
    public required Guid ElementTypeKey { get; init; }

    public string? ElementTypeAlias { get; init; }

    public int? MinAllowed { get; init; }

    public int? MaxAllowed { get; init; }
}
