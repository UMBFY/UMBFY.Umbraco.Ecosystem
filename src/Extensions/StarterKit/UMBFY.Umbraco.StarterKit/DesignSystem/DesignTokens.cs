using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.DesignSystem;

/// <summary>
/// Aggregate design token document with explicit schema versioning.
/// </summary>
public sealed record DesignTokens(
    string SchemaVersion,
    ColorPalette Colors,
    TypographyScale Typography,
    SpacingScale Spacing,
    ContainerSettings Containers,
    BreakpointSettings Breakpoints,
    IReadOnlyDictionary<string, string> Extensions)
{
    public static DesignTokens CreateNeutralDefaults() =>
        new(
            SchemaVersion: StarterKitSchemaVersions.DesignTokens,
            Colors: ColorPalette.NeutralDefaults,
            Typography: TypographyScale.NeutralDefaults,
            Spacing: SpacingScale.NeutralDefaults,
            Containers: ContainerSettings.NeutralDefaults,
            Breakpoints: BreakpointSettings.NeutralDefaults,
            Extensions: new Dictionary<string, string>(StringComparer.Ordinal));

    /// <summary>
    /// Flattens known tokens plus extension tokens into a single id→value map.
    /// Extension keys must not collide with known token ids.
    /// </summary>
    public IReadOnlyDictionary<string, string> ToFlatTokenMap()
    {
        Dictionary<string, string> map = new(StringComparer.Ordinal);

        foreach (KeyValuePair<string, string> pair in Colors.ToTokenMap()
                     .Concat(Typography.ToTokenMap())
                     .Concat(Spacing.ToTokenMap())
                     .Concat(Containers.ToTokenMap())
                     .Concat(Breakpoints.ToTokenMap()))
        {
            map[pair.Key] = pair.Value;
        }

        foreach (KeyValuePair<string, string> extension in Extensions)
        {
            map[extension.Key] = extension.Value;
        }

        return map;
    }
}
