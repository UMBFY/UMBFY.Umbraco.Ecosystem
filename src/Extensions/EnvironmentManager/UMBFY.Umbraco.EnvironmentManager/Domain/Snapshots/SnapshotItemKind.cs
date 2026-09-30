namespace UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

/// <summary>Normalized artifact kinds that future snapshots may contain.</summary>
public enum SnapshotItemKind
{
    DocumentType = 0,
    ElementType = 1,
    DataType = 2,
    Template = 3,
    Composition = 4,
    DictionaryItem = 5,
    Language = 6,
    Domain = 7,
    Content = 8,
    Media = 9,
}
