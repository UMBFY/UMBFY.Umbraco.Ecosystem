using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentEditing;
using Umbraco.Cms.Core.Models.Editors;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.ContentStudio.Apply;

/// <summary>Saves accepted texts as a draft. Never publishes, schedules, or unpublishes content.</summary>
/// <remarks>
/// Only the given properties are set. Umbraco's editing service replaces every property of the page, so all the others would
/// have to survive a conversion to the editor format and back. Pickers do not when they are given their stored value, and a
/// page would lose its header, settings and theme.
/// </remarks>
public sealed class UmbracoContentStudioDraftWriter : IContentStudioDraftWriter
{
    private readonly IContentService _content;
    private readonly IIdKeyMap _idKeys;
    private readonly IUserService _users;
    private readonly IDataTypeService _dataTypes;
    private readonly PropertyEditorCollection _editors;

    public UmbracoContentStudioDraftWriter(
        IContentService content,
        IIdKeyMap idKeys,
        IUserService users,
        IDataTypeService dataTypes,
        PropertyEditorCollection editors)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _idKeys = idKeys ?? throw new ArgumentNullException(nameof(idKeys));
        _users = users ?? throw new ArgumentNullException(nameof(users));
        _dataTypes = dataTypes ?? throw new ArgumentNullException(nameof(dataTypes));
        _editors = editors ?? throw new ArgumentNullException(nameof(editors));
    }

    public async Task<ContentStudioDraftWriteResult> UpdateDraftAsync(
        Guid contentKey,
        ContentUpdateModel updateModel,
        Guid userKey,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(updateModel);
        cancellationToken.ThrowIfCancellationRequested();

        Attempt<int> id = _idKeys.GetIdForKey(contentKey, UmbracoObjectTypes.Document);
        if ((id.Success ? _content.GetById(id.Result) : null) is not { Trashed: false } content)
            return Fail("NotFound", "The page no longer exists.");
        if (await _users.GetAsync(userKey).ConfigureAwait(false) is not { } user)
            return Fail("UserNotFound", "The user no longer exists.");

        foreach (PropertyValueModel change in updateModel.Properties ?? [])
        {
            if (content.Properties.FirstOrDefault(p => string.Equals(p.Alias, change.Alias, StringComparison.OrdinalIgnoreCase)) is not { } property)
                return Fail("PropertyTypeNotFound", $"The page has no field '{change.Alias}' any more.");

            // A shared field has no language, whatever language the text was written in.
            string? culture = property.PropertyType.Variations.HasFlag(ContentVariation.Culture) ? NullIfEmpty(change.Culture) : null;
            string? segment = property.PropertyType.Variations.HasFlag(ContentVariation.Segment) ? NullIfEmpty(change.Segment) : null;
            if (culture is null && property.PropertyType.Variations.HasFlag(ContentVariation.Culture))
                return Fail("ContentTypeCultureVarianceMismatch", $"Choose the language of '{change.Alias}'.");
            property.SetValue(await StoredValueAsync(content, property, culture, segment, change.Value).ConfigureAwait(false), culture, segment);
        }

        OperationResult saved = _content.Save(content, user.Id);
        return saved.Success
            ? new ContentStudioDraftWriteResult { Success = true, AfterContentVersionId = content.VersionId.ToString() }
            : Fail(saved.Result.ToString(), $"Draft update failed: {saved.Result}");
    }

    /// <summary>The value as Umbraco stores it, made by the field's own editor.</summary>
    private async Task<object?> StoredValueAsync(IContent content, IProperty property, string? culture, string? segment, object? value)
    {
        if (!_editors.TryGet(property.PropertyType.PropertyEditorAlias, out IDataEditor? editor))
            return value;
        IDataType? dataType = await _dataTypes.GetAsync(property.PropertyType.DataTypeKey).ConfigureAwait(false);
        return editor.GetValueEditor(dataType?.ConfigurationObject).FromEditor(
            new ContentPropertyData(value, dataType?.ConfigurationObject)
            {
                ContentKey = content.Key,
                PropertyTypeKey = property.PropertyType.Key,
            },
            property.GetValue(culture, segment));
    }

    private static ContentStudioDraftWriteResult Fail(string kind, string message) => new()
    {
        Success = false,
        FailureKind = kind,
        FailureMessage = message.Length <= 512 ? message : message[..512],
    };

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
