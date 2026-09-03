using System.ComponentModel;
using Umbraco.Cms.Core.Models;

namespace UMBFY.Umbraco.ContentGuard.Tests.Helpers;

internal sealed class FakeContentType : IContentType
{
    private readonly List<IPropertyType> _propertyTypes = new();

    public FakeContentType(string alias, params (string PropertyAlias, string EditorAlias)[] properties)
    {
        Alias = alias;
        foreach (var (propAlias, editorAlias) in properties)
            _propertyTypes.Add(new FakePropertyType(propAlias, editorAlias));
    }

    public string Alias { get; set; }
    public IEnumerable<IPropertyType> CompositionPropertyTypes => _propertyTypes;

    // Minimal interface implementation
    public int Id { get; set; }
    public Guid Key { get; set; }
    public DateTime CreateDate { get; set; }
    public DateTime UpdateDate { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public string? Icon { get; set; }
    public string? Thumbnail { get; set; }
    public int CreatorId { get; set; }
    public int ParentId { get; set; }
    public int Level { get; set; }
    public string Path { get; set; } = "";
    public int SortOrder { get; set; }
    public bool Trashed { get; set; }
    public bool IsContainer { get; set; }
    public bool IsElement { get; set; }
    public bool AllowedAsRoot { get; set; }
    public ContentVariation Variations { get; set; }
    public IEnumerable<ContentTypeSort>? AllowedContentTypes { get; set; }
    public IEnumerable<IPropertyGroup> PropertyGroups { get; set; } = [];
    public IEnumerable<IPropertyGroup> CompositionPropertyGroups => [];
    public IEnumerable<IPropertyType> PropertyTypes => _propertyTypes;
    public IEnumerable<int> CompositionIds() => [];
    public IEnumerable<IContentTypeComposition> ContentTypeComposition { get; set; } = [];
    public bool HasIdentity => Id > 0;
    public int? TemplateId { get; set; }
    public IEnumerable<ITemplate> AllowedTemplates { get; set; } = [];
    public bool IsPublishing => false;
    public Guid? ListView { get; set; }
    public int HistoryCleanup_KeepAllVersionsNewerThanDays { get; set; }
    public int HistoryCleanup_KeepLatestVersionPerDayForDays { get; set; }
    public bool HistoryCleanup_PreventCleanup { get; set; }
    public bool AddContentType(IContentTypeComposition contentType) => false;
    public bool RemoveContentType(string alias) => false;
    public bool ContentTypeCompositionExists(string alias) => false;
    public IEnumerable<IContentTypeComposition> GetOriginalComposedOfCompositions() => [];
    public void SetDefaultTemplate(ITemplate? template) { }
    public bool RemoveTemplate(ITemplate template) => false;
    public bool IsDirty() => false;
    public bool IsPropertyDirty(string propName) => false;
    public bool WasDirty() => false;
    public bool WasPropertyDirty(string propName) => false;
    public void ResetDirtyProperties() { }
    public void ResetDirtyProperties(bool rememberDirty) { }
    public void ResetWereDirtyProperties() { }
    public void ResetIdentity() { }
    public IPropertyType? AddPropertyType(IPropertyType propertyType, string propertyGroupAlias, string? propertyGroupName = null) => propertyType;
    public bool RemovePropertyType(string propertyTypeAlias) => false;
    public void AddPropertyGroup(string alias, string name) { }
    public bool RemovePropertyGroup(string alias) => false;
    public bool MovePropertyType(string propertyTypeAlias, string propertyGroupAlias) => false;
    public IPropertyType? AddPropertyType(IPropertyType propertyType) => propertyType;
    public bool PropertyTypeExists(string propertyTypeAlias) => _propertyTypes.Any(p => p.Alias == propertyTypeAlias);
    public event PropertyChangedEventHandler? PropertyChanged;
}
