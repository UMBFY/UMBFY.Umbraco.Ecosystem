using System.ComponentModel;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Tests.Helpers;

internal sealed class FakePropertyType : IPropertyType
{
    private readonly bool _variesByCulture;

    public FakePropertyType(string alias, string propertyEditorAlias, bool variesByCulture = false)
    {
        Alias = alias;
        PropertyEditorAlias = propertyEditorAlias;
        _variesByCulture = variesByCulture;
    }

    public string Alias { get; set; }
    public string PropertyEditorAlias { get; set; }
    public ContentVariation Variations { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int DataTypeId { get; set; }
    public Guid DataTypeKey { get; set; }
    public string? PropertyEditorUiAlias { get; set; }
    public ValueStorageType ValueStorageType { get; set; }
    public bool Mandatory { get; set; }
    public string? MandatoryMessage { get; set; }
    public string? ValidationRegExp { get; set; }
    public string? ValidationRegExpMessage { get; set; }
    public int SortOrder { get; set; }
    public Lazy<int>? PropertyGroupId { get; set; }
    public bool SupportsPublishing { get; set; }
    public int Id { get; set; }
    public Guid Key { get; set; }
    public DateTime CreateDate { get; set; }
    public DateTime UpdateDate { get; set; }
    public bool LabelOnTop { get; set; }
    public bool IsDirty() => false;
    public bool IsPropertyDirty(string propName) => false;
    public bool WasDirty() => false;
    public bool WasPropertyDirty(string propName) => false;
    public void ResetDirtyProperties() { }
    public void ResetDirtyProperties(bool rememberDirty) { }
    public void ResetWereDirtyProperties() { }
    public bool VariesByCulture() => _variesByCulture;
    public bool VariesBySegment() => false;
    public bool VariesByCultureAndSegment() => false;
    public bool SupportsVariation(string? culture, string? segment, bool wildcards = false) => true;
    public event PropertyChangedEventHandler? PropertyChanged;
}
