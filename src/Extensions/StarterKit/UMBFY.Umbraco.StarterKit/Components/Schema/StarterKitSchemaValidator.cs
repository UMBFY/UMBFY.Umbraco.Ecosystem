using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

public interface IStarterKitSchemaValidator
{
    Task<IReadOnlyList<string>> ValidateAsync(CancellationToken cancellationToken = default);
}

public sealed class StarterKitSchemaValidator : IStarterKitSchemaValidator
{
    private readonly IDataTypeService _dataTypes;
    private readonly IContentTypeService _contentTypes;
    private readonly IContentTypeContainerService _contentTypeFolders;
    private readonly IDataTypeContainerService _dataTypeFolders;

    public StarterKitSchemaValidator(
        IDataTypeService dataTypes,
        IContentTypeService contentTypes,
        IContentTypeContainerService contentTypeFolders,
        IDataTypeContainerService dataTypeFolders)
    {
        _dataTypes = dataTypes;
        _contentTypes = contentTypes;
        _contentTypeFolders = contentTypeFolders;
        _dataTypeFolders = dataTypeFolders;
    }

    public async Task<IReadOnlyList<string>> ValidateAsync(CancellationToken cancellationToken = default)
    {
        List<string> findings = [];

        foreach ((Guid key, string name, Guid? _) in SchemaFolderCatalog.DocumentTypeFolders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await _contentTypeFolders.GetAsync(key).ConfigureAwait(false) is null)
            {
                findings.Add("missing-doc-folder:" + name);
            }
        }

        foreach ((Guid key, string name, Guid? _) in SchemaFolderCatalog.DataTypeFolders)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (await _dataTypeFolders.GetAsync(key).ConfigureAwait(false) is null)
            {
                findings.Add("missing-dt-folder:" + name);
            }
        }

        foreach ((string name, Guid key) in StarterKitDataTypeCatalog.AllNamedKeys)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IDataType? dataType = await _dataTypes.GetAsync(key).ConfigureAwait(false);
            if (dataType is null)
            {
                findings.Add("missing-datatype:" + name);
                continue;
            }

            if (string.IsNullOrWhiteSpace(dataType.EditorUiAlias))
            {
                findings.Add("missing-ui-alias:" + name);
            }

            if (string.Equals(name, StarterKitDataTypeCatalog.ButtonGroupName, StringComparison.Ordinal) &&
                !string.Equals(dataType.EditorAlias, Constants.PropertyEditors.Aliases.BlockList, StringComparison.Ordinal))
            {
                findings.Add("button-group-not-block-list");
            }

            if (string.Equals(name, StarterKitDataTypeCatalog.PageSectionsName, StringComparison.Ordinal) &&
                !string.Equals(dataType.EditorAlias, Constants.PropertyEditors.Aliases.BlockGrid, StringComparison.Ordinal))
            {
                findings.Add("page-sections-not-block-grid");
            }
        }

        ValidateElement(ComponentSchemaAliases.HeroContent, "media", Constants.PropertyEditors.Aliases.MediaPicker3, findings);
        ValidateElement(ComponentSchemaAliases.HeroContent, "buttons", Constants.PropertyEditors.Aliases.BlockList, findings);
        ValidateElement(ComponentSchemaAliases.Button, "link", Constants.PropertyEditors.Aliases.MultiUrlPicker, findings);
        ValidateElement(ComponentSchemaAliases.FeatureGridContent, "items", Constants.PropertyEditors.Aliases.BlockList, findings);
        ValidateElement(ComponentSchemaAliases.CtaBannerContent, "buttons", Constants.PropertyEditors.Aliases.BlockList, findings);

        return findings;
    }

    private void ValidateElement(string alias, string propertyAlias, string expectedEditor, List<string> findings)
    {
        IContentType? type = _contentTypes.Get(alias);
        if (type is null)
        {
            findings.Add("missing-element:" + alias);
            return;
        }

        IPropertyType? property = type.PropertyTypes.FirstOrDefault(p =>
            string.Equals(p.Alias, propertyAlias, StringComparison.Ordinal));
        if (property is null)
        {
            findings.Add("missing-property:" + alias + "." + propertyAlias);
            return;
        }

        // DataTypeId lookup — PropertyType exposes PropertyEditorAlias in modern Umbraco.
        if (!string.IsNullOrWhiteSpace(property.PropertyEditorAlias) &&
            !string.Equals(property.PropertyEditorAlias, expectedEditor, StringComparison.Ordinal))
        {
            findings.Add(
                "wrong-editor:" + alias + "." + propertyAlias +
                " expected=" + expectedEditor +
                " actual=" + property.PropertyEditorAlias);
        }
    }
}
