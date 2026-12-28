using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public interface IBusinessProfileService
{
    Task<IReadOnlyList<BusinessProfileView>> ListAsync(IUser user, CancellationToken cancellationToken = default);

    Task<BusinessProfileView?> GetAsync(Guid id, IUser user, CancellationToken cancellationToken = default);

    Task<BusinessProfileView?> GetBySiteAsync(Guid siteRootKey, IUser user, CancellationToken cancellationToken = default);

    Task<BusinessProfileView> CreateAsync(
        BusinessProfileCreateRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessProfileView> UpdateAsync(
        Guid id,
        BusinessProfileUpdateRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessProfileView> UpdateBrandAsync(
        Guid id,
        BrandDocumentUpdateRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessProfileView> ArchiveAsync(
        Guid id,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessSiteAssignmentView> AssignSiteAsync(
        Guid profileId,
        BusinessSiteAssignmentRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task UnassignSiteAsync(
        Guid assignmentId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BusinessCultureOverrideView>> ListCultureOverridesAsync(
        Guid profileId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessCultureOverrideView> UpsertCultureOverrideAsync(
        Guid profileId,
        BusinessCultureOverrideWriteRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task DeleteCultureOverrideAsync(
        Guid overrideId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BusinessDocument> GetEffectiveBusinessAsync(
        Guid profileId,
        string? culture,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<BrandDocument> GetEffectiveBrandAsync(
        Guid profileId,
        string? culture,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<KnowledgeSourceView>> ListKnowledgeSourcesAsync(
        Guid profileId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeSourceView> RegisterKnowledgeSourceAsync(
        Guid profileId,
        KnowledgeSourceWriteRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<KnowledgeSourceView> UpdateKnowledgeSourceAsync(
        Guid sourceId,
        KnowledgeSourceWriteRequest request,
        IUser user,
        CancellationToken cancellationToken = default);

    Task DeleteKnowledgeSourceAsync(
        Guid sourceId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);
}
