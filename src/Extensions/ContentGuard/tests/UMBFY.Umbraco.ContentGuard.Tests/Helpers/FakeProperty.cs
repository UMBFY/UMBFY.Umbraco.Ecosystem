using System.ComponentModel;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Tests.Helpers;

internal sealed class FakeProperty : IProperty
{
    private readonly object? _value;
    private readonly string? _culture;

    public FakeProperty(
        string alias,
        string propertyEditorAlias,
        object? value,
        string? culture = null,
        bool variesByCulture = false)
    {
        _value = value;
        _culture = culture;
        Alias = alias;
        PropertyType = new FakePropertyType(alias, propertyEditorAlias, variesByCulture);

        if (variesByCulture && culture is not null)
        {
            Values = [new PropertyValue { Culture = culture, Segment = null, EditedValue = value, PublishedValue = value }];
        }
        else
        {
            Values = [new PropertyValue { Culture = null, Segment = null, EditedValue = value, PublishedValue = value }];
        }
    }

    public string Alias { get; }
    public IPropertyType PropertyType { get; set; }
    public IReadOnlyCollection<IPropertyValue> Values { get; set; }
    public int Id { get; set; }
    public Guid Key { get; set; }
    public DateTime CreateDate { get; set; }
    public DateTime UpdateDate { get; set; }
    public int PropertyTypeId => PropertyType.Id;
    public bool IsDirty() => false;
    public bool IsPropertyDirty(string propName) => false;
    public bool WasDirty() => false;
    public bool WasPropertyDirty(string propName) => false;
    public void ResetDirtyProperties() { }
    public void ResetDirtyProperties(bool rememberDirty) { }
    public void ResetWereDirtyProperties() { }

    public object? GetValue(string? culture = null, string? segment = null, bool published = false) => _value;

    public void SetValue(object? value, string? culture = null, string? segment = null) { }

    public event PropertyChangedEventHandler? PropertyChanged;
}
