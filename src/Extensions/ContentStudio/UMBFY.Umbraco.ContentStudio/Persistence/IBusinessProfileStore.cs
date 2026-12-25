using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

public interface IBusinessProfileStore
{
    Task<IReadOnlyList<BusinessProfileDto>> ListProfilesAsync(CancellationToken cancellationToken = default);

    Task<BusinessProfileDto?> GetProfileAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BusinessProfileDto?> FindProfileByNameAsync(string displayName, CancellationToken cancellationToken = default);

    Task InsertProfileAsync(BusinessProfileDto dto, BusinessAuditDto audit, CancellationToken cancellationToken = default);

    Task<bool> UpdateProfileAsync(
        BusinessProfileDto dto,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BusinessSiteAssignmentDto>> ListAssignmentsAsync(
        Guid? profileId = null,
        CancellationToken cancellationToken = default);

    Task<BusinessSiteAssignmentDto?> GetAssignmentBySiteAsync(
        Guid siteRootKey,
        CancellationToken cancellationToken = default);

    Task UpsertAssignmentAsync(
        BusinessSiteAssignmentDto dto,
        BusinessSiteAssignmentDto? previousForSite,
        int? expectedPreviousRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<BusinessSiteAssignmentDto?> GetAssignmentAsync(Guid id, CancellationToken cancellationToken = default);

    Task<bool> DeleteAssignmentAsync(
        Guid id,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Archives a profile and deletes every current site assignment in one transaction.
    /// </summary>
    Task<bool> ArchiveProfileClearingAssignmentsAsync(
        BusinessProfileDto dto,
        int expectedRevision,
        IReadOnlyList<BusinessSiteAssignmentDto> assignments,
        BusinessAuditDto profileAudit,
        IReadOnlyList<BusinessAuditDto> assignmentAudits,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BusinessCultureOverrideDto>> ListCultureOverridesAsync(
        Guid profileId,
        CancellationToken cancellationToken = default);

    Task<BusinessCultureOverrideDto?> GetCultureOverrideAsync(
        Guid profileId,
        string culture,
        CancellationToken cancellationToken = default);

    Task InsertCultureOverrideAsync(
        BusinessCultureOverrideDto dto,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateCultureOverrideAsync(
        BusinessCultureOverrideDto dto,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteCultureOverrideAsync(
        Guid id,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<KnowledgeSourceDto>> ListKnowledgeSourcesAsync(
        Guid profileId,
        CancellationToken cancellationToken = default);

    Task<KnowledgeSourceDto?> GetKnowledgeSourceAsync(Guid id, CancellationToken cancellationToken = default);

    Task InsertKnowledgeSourceAsync(
        KnowledgeSourceDto dto,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<bool> UpdateKnowledgeSourceAsync(
        KnowledgeSourceDto dto,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteKnowledgeSourceAsync(
        Guid id,
        int expectedRevision,
        BusinessAuditDto audit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<BusinessAuditDto>> ListAuditAsync(
        Guid? profileId = null,
        int take = 100,
        CancellationToken cancellationToken = default);
}
