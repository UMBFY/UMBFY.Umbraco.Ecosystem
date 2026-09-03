using System.ComponentModel;
using System.Globalization;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;

namespace UMBFY.Umbraco.ContentGuard.Tests.Helpers;

internal sealed class FakeContent : IContent
{
    private readonly List<IProperty> _properties = new();

    public FakeContent(Guid key, string contentTypeAlias = "testPage")
    {
        Key = key;
        ContentType = new FakeSimpleContentType(contentTypeAlias);
    }

    public FakeContent WithProperty(string alias, string editorAlias, object? value, string? culture = null, bool variesByCulture = false)
    {
        _properties.Add(new FakeProperty(alias, editorAlias, value, culture, variesByCulture));
        return this;
    }

    public Guid Key { get; set; }
    public ISimpleContentType ContentType { get; set; }
    public IPropertyCollection Properties => new PropertyCollection(_properties);
    public int Id { get; set; }
    public DateTime CreateDate { get; set; }
    public DateTime UpdateDate { get; set; }
    public int CreatorId { get; set; }
    public int ParentId { get; set; }
    public int Level { get; set; }
    public string Path { get; set; } = "-1";
    public int SortOrder { get; set; }
    public int ContentTypeId { get; set; }
    public int WriterId { get; set; }
    public int VersionId { get; set; }
    public string? Name { get; set; }
    public bool Trashed { get; set; }
    public bool Published { get; set; }
    public ContentStatus ContentStatus => ContentStatus.Published;
    public bool Edited { get; set; }
    public DateTime? PublishDate { get; set; }
    public string? PublishName { get; set; }
    public int? PublisherId { get; set; }
    public int? PublishedVersionId { get; set; }
    public bool Blueprint { get; set; }
    public int? TemplateId { get; set; }
    public IReadOnlyDictionary<string, string?> CultureInfos { get; set; } = new Dictionary<string, string?>();
    public int? DeletedId { get; set; }
    public bool IsDirty() => false;
    public bool IsPropertyDirty(string propName) => false;
    public bool WasDirty() => false;
    public bool WasPropertyDirty(string propName) => false;
    public void ResetDirtyProperties() { }
    public void ResetDirtyProperties(bool rememberDirty) { }
    public void ResetWereDirtyProperties() { }

    public bool HasIdentity => Id > 0;
    public bool HasProperty(string propertyTypeAlias) => _properties.Any(p => p.Alias == propertyTypeAlias);
    public object? GetValue(string propertyTypeAlias, string? culture = null, string? segment = null, bool published = false) =>
        _properties.FirstOrDefault(p => p.Alias == propertyTypeAlias)?.GetValue(culture, segment, published);
    public TValue? GetValue<TValue>(string propertyTypeAlias, string? culture = null, string? segment = null, bool published = false) =>
        (TValue?)GetValue(propertyTypeAlias, culture, segment, published);
    public void SetValue(string propertyTypeAlias, object? value, string? culture = null, string? segment = null) { }
    public void SetCultureName(string? name, string? culture) { }
    public string? GetCultureName(string? culture) => null;
    public string? GetPublishName(string? culture) => null;
    public DateTime? GetPublishDate(string? culture) => null;
    public IEnumerable<string> AvailableCultures => [];
    public IEnumerable<string> PublishedCultures => [];
    public IEnumerable<string> EditedCultures => [];
    public bool IsCultureAvailable(string culture) => false;
    public bool IsCulturePublished(string culture) => false;
    public bool IsCultureEdited(string culture) => false;
    public ContentScheduleCollection ContentSchedule { get; set; } = new();
    public void ChangeContentType(ISimpleContentType contentType) { }
    public void ChangeTrashedState(bool isTrashed, int parentId = -20) { }
    public void CopyFrom(IContent other, string? culture = null) { }
    public void CopyAllValues(IContent other) { }
    public void ResetIdentity() { }

    public event PropertyChangedEventHandler? PropertyChanged;
}

internal sealed class FakeSimpleContentType : ISimpleContentType
{
    public FakeSimpleContentType(string alias)
    {
        Alias = alias;
    }

    public int Id { get; set; }
    public Guid Key { get; set; }
    public string Alias { get; set; }
    public bool IsElement { get; set; }
    public ContentVariation Variations { get; set; }
}
