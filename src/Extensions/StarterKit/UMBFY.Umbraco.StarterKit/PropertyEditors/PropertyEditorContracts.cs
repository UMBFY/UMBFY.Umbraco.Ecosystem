namespace UMBFY.Umbraco.StarterKit.PropertyEditors;

/// <summary>
/// Reusable property editor contract metadata.
/// </summary>
public interface IPropertyEditorContract
{
    string Alias { get; }

    string Name { get; }

    string SettingsSchemaId { get; }
}

/// <summary>
/// Settings schema metadata for a property editor.
/// </summary>
public sealed record PropertyEditorSettingsSchema(
    string SchemaId,
    string Version,
    IReadOnlyDictionary<string, string> Fields);

/// <summary>
/// Catalog-backed property editor contract for SK-03 editors.
/// </summary>
public sealed class CatalogPropertyEditorContract : IPropertyEditorContract
{
    public CatalogPropertyEditorContract(PropertyEditorDescriptor descriptor)
    {
        Alias = descriptor.Alias;
        Name = descriptor.Name;
        SettingsSchemaId = descriptor.ValueSchemaId;
    }

    public string Alias { get; }

    public string Name { get; }

    public string SettingsSchemaId { get; }
}
