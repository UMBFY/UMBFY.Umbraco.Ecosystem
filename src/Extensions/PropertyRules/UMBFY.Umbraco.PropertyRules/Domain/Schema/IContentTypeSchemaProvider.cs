namespace UMBFY.Umbraco.PropertyRules.Domain.Schema;

/// <summary>
/// Reads content type schema. Abstracted so the validator, the picker API and the
/// evaluation tests all work against the same shape, and so the domain never takes a
/// direct dependency on Umbraco's type services.
/// </summary>
public interface IContentTypeSchemaProvider
{
    /// <summary>One content type's schema, or null when it no longer exists.</summary>
    Task<ContentTypeSchema?> GetAsync(Guid contentTypeKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Every Document Type and Element Type that can carry rules, without their properties,
    /// for the central management view's filters.
    /// </summary>
    Task<IReadOnlyList<ContentTypeSchema>> GetAllAsync(CancellationToken cancellationToken = default);
}
