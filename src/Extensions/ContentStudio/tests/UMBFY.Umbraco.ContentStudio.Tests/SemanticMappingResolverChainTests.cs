using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Rules;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class SemanticMappingResolverChainTests
{
    [Fact]
    public void CultureSpecific_Beats_AllCultures()
    {
        ContentTypeProfile type = Typed("page", "enTitle", "anyTitle");
        List<SemanticMappingDto> rows =
        [
            ExplicitRow(type, "anyTitle", culture: ""),
            ExplicitRow(type, "enTitle", culture: "en-GB"),
        ];

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(
            type, SemanticRole.SeoTitle, Guid.Empty, "en-GB", typeMappings: rows);

        Assert.Equal(SemanticMappingConfidence.Explicit, mapping.Confidence);
        Assert.Equal("enTitle", mapping.PropertyAlias);
    }

    [Fact]
    public void ExplicitNone_IsDistinctFromUnmapped()
    {
        // "seoTitle" is a clear match, so only the decision keeps Content Studio away from it.
        ContentTypeProfile type = Typed("utility", "seoTitle");
        SemanticMappingDto row = NoneRow(type, SemanticRole.SeoTitle);

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(
            type, SemanticRole.SeoTitle, Guid.Empty, null, typeMappings: [row]);

        Assert.Equal(SemanticMappingConfidence.ExplicitNone, mapping.Confidence);
        Assert.Null(mapping.PropertyAlias);
        Assert.False(mapping.IsWriteEligible);
    }

    [Fact]
    public void AmbiguousCompositions_AreNotResolvedArbitrarily()
    {
        Guid compA = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Guid compB = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        ContentTypeProfile baseType = Typed("page", "titleA", "titleB");
        ContentTypeProfile type = new()
        {
            Key = baseType.Key,
            Alias = baseType.Alias,
            Name = baseType.Name,
            IsElement = false,
            Properties = baseType.Properties,
            Compositions =
            [
                new CompositionRef { Key = compA, Alias = "seoA" },
                new CompositionRef { Key = compB, Alias = "seoB" },
            ],
        };

        List<SemanticMappingDto> rows =
        [
            CompositionRow(compA, "seoA", "titleA"),
            CompositionRow(compB, "seoB", "titleB"),
        ];

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(
            type, SemanticRole.SeoTitle, Guid.Empty, null, compositionMappings: rows, typeMappings: rows);

        Assert.Equal(SemanticMappingConfidence.Ambiguous, mapping.Confidence);
        Assert.Equal(SemanticMappingStatus.Ambiguous, mapping.Status);
        Assert.False(mapping.IsWriteEligible);
    }

    [Fact]
    public void Drift_MarksNeedsReview_AndBlocksWriteEligibility()
    {
        ContentTypeProfile type = Typed("page", "seoTitle");
        SemanticMappingDto row = ExplicitRow(type, "seoTitle", fingerprint: "stale-fingerprint");

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(
            type, SemanticRole.SeoTitle, Guid.Empty, null, typeMappings: [row]);

        Assert.Equal(SemanticMappingConfidence.Explicit, mapping.Confidence);
        Assert.Equal(SemanticMappingStatus.NeedsReview, mapping.Status);
        Assert.False(mapping.IsWriteEligible);
    }

    [Fact]
    public void BrokenProperty_IsBroken()
    {
        ContentTypeProfile type = Typed("page", "other");
        SemanticMappingDto row = ExplicitRow(type, "missingAlias");

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(
            type, SemanticRole.SeoTitle, Guid.Empty, null, typeMappings: [row]);

        Assert.Equal(SemanticMappingStatus.Broken, mapping.Status);
        Assert.False(mapping.IsWriteEligible);
    }

    [Fact]
    public void SiteMapping_Beats_InstallationDefault()
    {
        Guid site = Guid.Parse("11111111-1111-1111-1111-111111111111");
        ContentTypeProfile type = Typed("page", "siteTitle", "defaultTitle");
        List<SemanticMappingDto> rows =
        [
            ExplicitRow(type, "defaultTitle", siteRoot: Guid.Empty),
            ExplicitRow(type, "siteTitle", siteRoot: site),
        ];

        SemanticPropertyMapping mapping = new SemanticPropertyResolver().Resolve(
            type, SemanticRole.SeoTitle, site, null, typeMappings: rows);

        Assert.Equal("siteTitle", mapping.PropertyAlias);
    }

    [Fact]
    public void NewRoles_AreAppendOnly_AndIncludeGenerationRoles()
    {
        Assert.Contains(SemanticRole.SupportingHeading, SemanticRole.All);
        Assert.Contains(SemanticRole.CtaText, SemanticRole.All);
        Assert.Contains(SemanticRole.CtaDestination, SemanticRole.All);
        Assert.Contains(SemanticRole.ComponentPurpose, SemanticRole.All);
        Assert.DoesNotContain(SemanticRole.ComponentPurpose, SemanticRole.PropertyRoles);
        Assert.Equal(SemanticRole.All.Count, SemanticRole.All.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void ExplicitNone_MakesMainContentNotApplicable_InHealth()
    {
        ContentTypeProfile type = Typed("page", "colour");
        SemanticMappingDto row = NoneRow(type, SemanticRole.MainContent);
        var store = new InMemorySemanticMappingStore([row]);
        var resolver = new SemanticPropertyResolver(store);

        ContentHealthFinding finding = new ExpectedMainContentRule().Evaluate(new ContentAssessmentContext
        {
            ContentKey = Guid.NewGuid(),
            ContentName = "Page",
            DocumentTypeAlias = type.Alias,
            AssessmentScope = ContentAssessmentScope.Draft,
            SchemaFingerprint = "fp",
            DocumentType = type,
            Semantics = resolver,
            GetPropertyValue = _ => null,
            IsPropertyReadable = _ => true,
            SiblingSeoTitleCounts = new Dictionary<string, int>(),
            SiblingSeoDescriptionCounts = new Dictionary<string, int>(),
        });

        Assert.Equal(ContentHealthEvaluationStatus.NotApplicable, finding.Status);
    }

    [Fact]
    public void ResolveAll_IncludesNewPropertyRoles()
    {
        ContentTypeProfile type = Typed("empty");
        IReadOnlyList<SemanticPropertyMapping> all = new SemanticPropertyResolver().ResolveAll(type);
        Assert.Equal(SemanticRole.PropertyRoles.Count, all.Count);
        Assert.All(all, m => Assert.Equal(SemanticMappingConfidence.Unmapped, m.Confidence));
    }

    private static ContentTypeProfile Typed(string alias, params string[] propertyAliases) =>
        HealthTestData.DocumentType(alias, propertyAliases.Select(a => HealthTestData.Property(a)).ToArray());

    private static SemanticMappingDto ExplicitRow(
        ContentTypeProfile type,
        string propertyAlias,
        Guid? siteRoot = null,
        string culture = "",
        string role = SemanticRole.SeoTitle,
        string? fingerprint = null)
    {
        PropertyCapability? property = type.Properties.FirstOrDefault(p =>
            string.Equals(p.Alias, propertyAlias, StringComparison.OrdinalIgnoreCase));
        return new SemanticMappingDto
        {
            Id = Guid.NewGuid(),
            SiteRootKey = siteRoot ?? Guid.Empty,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = culture,
            Role = role,
            Disposition = SemanticMappingDisposition.Property,
            PropertyTypeKey = property?.Key,
            PropertyAlias = propertyAlias,
            Source = SemanticMappingSource.Explicit,
            BindingFingerprint = fingerprint
                ?? (property is null
                    ? "missing"
                    : BindingFingerprint.ForProperty(type, property, role)),
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
        };
    }

    private static SemanticMappingDto NoneRow(ContentTypeProfile type, string role) =>
        new()
        {
            Id = Guid.NewGuid(),
            SiteRootKey = Guid.Empty,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = "",
            Role = role,
            Disposition = SemanticMappingDisposition.None,
            Source = SemanticMappingSource.Explicit,
            BindingFingerprint = BindingFingerprint.ForNone(type, role),
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
        };

    private static SemanticMappingDto CompositionRow(Guid compositionKey, string alias, string propertyAlias) =>
        new()
        {
            Id = Guid.NewGuid(),
            SiteRootKey = Guid.Empty,
            ScopeKind = SemanticScopeKind.Composition,
            ContentTypeKey = compositionKey,
            ContentTypeAlias = alias,
            Culture = "",
            Role = SemanticRole.SeoTitle,
            Disposition = SemanticMappingDisposition.Property,
            PropertyAlias = propertyAlias,
            Source = SemanticMappingSource.Explicit,
            BindingFingerprint = "comp",
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
        };

    private sealed class InMemorySemanticMappingStore : ISemanticMappingStore
    {
        private readonly List<SemanticMappingDto> _rows;

        public InMemorySemanticMappingStore(IEnumerable<SemanticMappingDto> rows) => _rows = rows.ToList();

        public Task<IReadOnlyList<SemanticMappingDto>> ListMappingsAsync(
            Guid? siteRootKey = null, Guid? contentTypeKey = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticMappingDto>>(_rows);

        public Task<SemanticMappingDto?> GetMappingAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult(_rows.FirstOrDefault(r => r.Id == id));

        public Task<SemanticMappingDto?> FindMappingAsync(
            Guid siteRootKey, string scopeKind, Guid contentTypeKey, string culture, string role,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(_rows.FirstOrDefault(r =>
                r.SiteRootKey == siteRootKey && r.ContentTypeKey == contentTypeKey
                && r.Culture == culture && r.Role == role));

        public Task InsertMappingAsync(SemanticMappingDto dto, CancellationToken cancellationToken = default)
        {
            _rows.Add(dto);
            return Task.CompletedTask;
        }

        public Task<bool> UpdateMappingAsync(SemanticMappingDto dto, int expectedRevision, CancellationToken cancellationToken = default)
        {
            SemanticMappingDto? existing = _rows.FirstOrDefault(r => r.Id == dto.Id);
            if (existing is null || existing.Revision != expectedRevision)
                return Task.FromResult(false);
            _rows.Remove(existing);
            _rows.Add(dto);
            return Task.FromResult(true);
        }

        public Task<bool> DeleteMappingAsync(Guid id, int expectedRevision, CancellationToken cancellationToken = default)
        {
            SemanticMappingDto? existing = _rows.FirstOrDefault(r => r.Id == id && r.Revision == expectedRevision);
            if (existing is null)
                return Task.FromResult(false);
            _rows.Remove(existing);
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<SemanticGuidanceDto>> ListGuidanceAsync(
            Guid? siteRootKey = null, Guid? contentTypeKey = null, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<SemanticGuidanceDto>>([]);

        public Task<SemanticGuidanceDto?> GetGuidanceAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<SemanticGuidanceDto?>(null);

        public Task InsertGuidanceAsync(SemanticGuidanceDto dto, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<bool> UpdateGuidanceAsync(SemanticGuidanceDto dto, int expectedRevision, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task<bool> DeleteGuidanceAsync(Guid id, int expectedRevision, CancellationToken cancellationToken = default) =>
            Task.FromResult(false);

        public Task AppendAuditAsync(SemanticAuditDto dto, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task ApplyImportAsync(
            IReadOnlyList<SemanticMappingDto> mappings,
            IReadOnlyList<SemanticGuidanceDto> guidance,
            IReadOnlyList<SemanticAuditDto> audit,
            CancellationToken cancellationToken = default)
        {
            _rows.AddRange(mappings);
            return Task.CompletedTask;
        }
    }
}
