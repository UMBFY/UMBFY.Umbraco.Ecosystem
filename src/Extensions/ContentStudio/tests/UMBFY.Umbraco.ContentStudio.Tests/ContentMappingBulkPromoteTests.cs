using UMBFY.Umbraco.ContentStudio.Discovery;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Semantics;
using UMBFY.Umbraco.ContentStudio.Tests.Helpers;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentMappingBulkPromoteTests
{
    [Fact]
    public async Task BulkPromote_SkipsExistingApproved_WithoutOverwrite()
    {
        ContentTypeProfile type = new()
        {
            Key = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Alias = "contentPage",
            Name = "Content Page",
            IsElement = false,
            Properties =
            [
                new PropertyCapability
                {
                    Key = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    Alias = "seoTitle",
                    Name = "SEO Title",
                    DataTypeKey = Guid.NewGuid(),
                    PropertyEditorAlias = "Umbraco.TextBox",
                    Kind = PropertyEditorKind.ShortText,
                    Supported = true,
                },
            ],
            Compositions = [],
        };

        var store = new InMemorySemanticMappingStore();
        string fingerprint = BindingFingerprint.ForProperty(type, type.Properties[0], SemanticRole.SeoTitle);
        await store.InsertMappingAsync(new SemanticMappingDto
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            SiteRootKey = Guid.Empty,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = "",
            Role = SemanticRole.SeoTitle,
            Disposition = SemanticMappingDisposition.Property,
            PropertyTypeKey = type.Properties[0].Key,
            PropertyAlias = "seoTitle",
            Source = SemanticMappingSource.Explicit,
            BindingFingerprint = fingerprint,
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.NewGuid(),
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.NewGuid(),
        });

        var schema = new FixedSchema(type);
        var service = new SemanticMappingService(store, schema, new SemanticPropertyResolver(store));

        SemanticBulkPromoteResult result = await service.PromoteSuggestionsBulkAsync(
            new SemanticBulkPromoteRequest
            {
                Items =
                [
                    new SemanticMappingWriteRequest
                    {
                        SiteRootKey = Guid.Empty,
                        ScopeKind = SemanticScopeKind.DocumentType,
                        ContentTypeKey = type.Key,
                        ContentTypeAlias = type.Alias,
                        Culture = null,
                        Role = SemanticRole.SeoTitle,
                        Disposition = SemanticMappingDisposition.Property,
                        PropertyTypeKey = type.Properties[0].Key,
                        PropertyAlias = "seoTitle",
                    },
                ],
            },
            Guid.NewGuid());

        Assert.Empty(result.Created);
        Assert.Single(result.Skipped);
        Assert.Empty(result.Failures);
        Assert.Contains("already exists", result.Skipped[0].Reason, StringComparison.OrdinalIgnoreCase);

        IReadOnlyList<SemanticMappingDto> rows = await store.ListMappingsAsync();
        Assert.Single(rows);
        Assert.Equal(1, rows[0].Revision);
        Assert.Equal(SemanticMappingSource.Explicit, rows[0].Source);
    }

    [Fact]
    public async Task BulkPromote_SkipsExistingExplicitNone_WithoutOverwrite()
    {
        ContentTypeProfile type = new()
        {
            Key = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            Alias = "contentPage",
            Name = "Content Page",
            IsElement = false,
            Properties =
            [
                new PropertyCapability
                {
                    Key = Guid.Parse("22222222-2222-2222-2222-222222222222"),
                    Alias = "seoTitle",
                    Name = "SEO Title",
                    DataTypeKey = Guid.NewGuid(),
                    PropertyEditorAlias = "Umbraco.TextBox",
                    Kind = PropertyEditorKind.ShortText,
                    Supported = true,
                },
            ],
            Compositions = [],
        };

        var store = new InMemorySemanticMappingStore();
        await store.InsertMappingAsync(new SemanticMappingDto
        {
            Id = Guid.Parse("44444444-4444-4444-4444-444444444444"),
            SiteRootKey = Guid.Empty,
            ScopeKind = SemanticScopeKind.DocumentType,
            ContentTypeKey = type.Key,
            ContentTypeAlias = type.Alias,
            Culture = "",
            Role = SemanticRole.SeoTitle,
            Disposition = SemanticMappingDisposition.None,
            PropertyTypeKey = null,
            PropertyAlias = null,
            Source = SemanticMappingSource.Explicit,
            BindingFingerprint = BindingFingerprint.ForNone(type, SemanticRole.SeoTitle),
            Status = SemanticMappingStatus.Valid,
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = Guid.NewGuid(),
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = Guid.NewGuid(),
        });

        var service = new SemanticMappingService(store, new FixedSchema(type), new SemanticPropertyResolver(store));

        SemanticBulkPromoteResult result = await service.PromoteSuggestionsBulkAsync(
            new SemanticBulkPromoteRequest
            {
                Items =
                [
                    new SemanticMappingWriteRequest
                    {
                        SiteRootKey = Guid.Empty,
                        ScopeKind = SemanticScopeKind.DocumentType,
                        ContentTypeKey = type.Key,
                        ContentTypeAlias = type.Alias,
                        Culture = null,
                        Role = SemanticRole.SeoTitle,
                        Disposition = SemanticMappingDisposition.Property,
                        PropertyTypeKey = type.Properties[0].Key,
                        PropertyAlias = "seoTitle",
                    },
                ],
            },
            Guid.NewGuid());

        Assert.Empty(result.Created);
        Assert.Single(result.Skipped);
        Assert.Empty(result.Failures);

        IReadOnlyList<SemanticMappingDto> rows = await store.ListMappingsAsync();
        Assert.Single(rows);
        Assert.Equal(SemanticMappingDisposition.None, rows[0].Disposition);
        Assert.Equal(1, rows[0].Revision);
    }

    private sealed class FixedSchema(ContentTypeProfile type) : ISchemaDiscoveryService
    {
        public Task<SchemaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new SchemaSnapshot
            {
                Fingerprint = "fp",
                GeneratedUtc = DateTimeOffset.UtcNow,
                DocumentTypes = [type],
                ElementTypes = [],
                Coverage = new CapabilityCoverage
                {
                    PropertyCount = type.Properties.Count,
                    SupportedCount = type.Properties.Count,
                    UnsupportedCount = 0,
                    UnknownCount = 0,
                },
            });
    }
}
