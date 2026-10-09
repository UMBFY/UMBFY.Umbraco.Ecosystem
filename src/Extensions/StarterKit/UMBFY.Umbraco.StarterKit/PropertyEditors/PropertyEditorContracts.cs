namespace UMBFY.Umbraco.StarterKit.PropertyEditors;

/// <summary>
/// Reusable property editor contract. Full editor registration belongs to later phases.
/// </summary>
public interface IPropertyEditorContract
{
    string Alias { get; }

    string Name { get; }

    string SettingsSchemaId { get; }
}

/// <summary>
/// Settings schema metadata for a future property editor.
/// </summary>
public sealed record PropertyEditorSettingsSchema(
    string SchemaId,
    string Version,
    IReadOnlyDictionary<string, string> Fields);
