using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// Describes a property to ensure on an Element/Document Type with tab grouping.
/// <see cref="ReconcileSortOrder"/> also moves an existing property to <see cref="SortOrder"/> on upgrade (only
/// set where the package placed a new property next to it); other existing properties keep an agency's order.
/// </summary>
public sealed record SchemaPropertyDefinition(
    string Alias,
    string Name,
    IDataType DataType,
    string GroupAlias,
    string GroupName,
    int SortOrder,
    string? Description = null,
    bool Mandatory = false,
    bool IsLegacy = false,
    bool LabelOnTop = false,
    bool ReconcileSortOrder = false);
