using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.EnvironmentManager.Security;
using UMBFY.Umbraco.EnvironmentManager.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Snapshots;

public sealed class SnapshotDeterminismTests
{
    [Fact]
    public void RepeatedSnapshots_SameState_ProduceSameStateFingerprint()
    {
        SnapshotItem[] itemsA = BuildSampleItems(orderSeed: 1);
        SnapshotItem[] itemsB = BuildSampleItems(orderSeed: 2);

        var snapshotA = new EnvironmentSnapshot(
            Guid.NewGuid(),
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            DateTimeOffset.Parse("2026-10-02T10:00:00Z"),
            SnapshotSchemaVersion.CurrentLabel,
            itemsA);

        var snapshotB = new EnvironmentSnapshot(
            Guid.NewGuid(),
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            DateTimeOffset.Parse("2026-10-02T10:01:00Z"),
            SnapshotSchemaVersion.CurrentLabel,
            itemsB);

        Assert.NotEqual(snapshotA.SnapshotId, snapshotB.SnapshotId);
        Assert.NotEqual(snapshotA.CapturedUtc, snapshotB.CapturedUtc);
        Assert.Equal(snapshotA.StateFingerprint, snapshotB.StateFingerprint);
    }

    [Fact]
    public void RandomizedSourceOrdering_ProducesSameItemFingerprints()
    {
        var payload = new
        {
            key = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            alias = "article",
            name = "Article",
            propertyGroups = new object[]
            {
                new { sortOrder = 1, alias = "content", name = "Content", properties = new object[] { new { alias = "body", sortOrder = 1 }, new { alias = "title", sortOrder = 0 } } },
                new { sortOrder = 0, alias = "settings", name = "Settings", properties = Array.Empty<object>() },
            },
        };

        var reordered = new
        {
            name = "Article",
            alias = "article",
            key = Guid.Parse("11111111-1111-1111-1111-111111111111"),
            propertyGroups = new object[]
            {
                new { name = "Settings", alias = "settings", sortOrder = 0, properties = Array.Empty<object>() },
                new { name = "Content", alias = "content", sortOrder = 1, properties = new object[] { new { sortOrder = 0, alias = "title" }, new { sortOrder = 1, alias = "body" } } },
            },
        };

        SnapshotItem a = SnapshotItemFactory.Create(
            SnapshotItemKind.DocumentType,
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "Article",
            payload,
            logicalAlias: "article");
        SnapshotItem b = SnapshotItemFactory.Create(
            SnapshotItemKind.DocumentType,
            Guid.Parse("11111111-1111-1111-1111-111111111111"),
            "Article",
            reordered,
            logicalAlias: "article");

        Assert.Equal(a.Fingerprint, b.Fingerprint);
        Assert.Equal(a.CanonicalData, b.CanonicalData);
    }

    [Fact]
    public void JsonPropertyOrderDifferences_ProduceSameFingerprint()
    {
        string jsonA = """{"alias":"article","key":"11111111-1111-1111-1111-111111111111","name":"Article"}""";
        string jsonB = """{"name":"Article","key":"11111111-1111-1111-1111-111111111111","alias":"article"}""";

        string canonicalA = SnapshotCanonicalizer.CanonicalizeJson(jsonA);
        string canonicalB = SnapshotCanonicalizer.CanonicalizeJson(jsonB);
        Assert.Equal(canonicalA, canonicalB);

        string fpA = SnapshotFingerprint.ComputeItemFingerprint(
            SnapshotSchemaVersion.CurrentLabel,
            SnapshotItemKind.DocumentType,
            "documenttype:11111111-1111-1111-1111-111111111111",
            canonicalA);
        string fpB = SnapshotFingerprint.ComputeItemFingerprint(
            SnapshotSchemaVersion.CurrentLabel,
            SnapshotItemKind.DocumentType,
            "documenttype:11111111-1111-1111-1111-111111111111",
            canonicalB);
        Assert.Equal(fpA, fpB);
    }

    [Fact]
    public void SemanticChange_ChangesItemAndSnapshotFingerprints()
    {
        var before = new { alias = "article", mandatory = false, name = "Article" };
        var after = new { alias = "article", mandatory = true, name = "Article" };

        SnapshotItem itemA = SnapshotItemFactory.Create(
            SnapshotItemKind.DocumentType,
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "Article",
            before,
            logicalAlias: "article");
        SnapshotItem itemC = SnapshotItemFactory.Create(
            SnapshotItemKind.DocumentType,
            Guid.Parse("22222222-2222-2222-2222-222222222222"),
            "Article",
            after,
            logicalAlias: "article");

        Assert.NotEqual(itemA.Fingerprint, itemC.Fingerprint);

        var snapshotA = new EnvironmentSnapshot(
            Guid.NewGuid(),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            [itemA]);
        var snapshotC = new EnvironmentSnapshot(
            Guid.NewGuid(),
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            [itemC]);

        Assert.NotEqual(snapshotA.StateFingerprint, snapshotC.StateFingerprint);
    }

    [Fact]
    public void IrrelevantMetadata_DoesNotChangeLogicalFingerprints()
    {
        var logical = new { alias = "home", key = Guid.Parse("33333333-3333-3333-3333-333333333333"), name = "Home" };
        SnapshotItem item = SnapshotItemFactory.Create(
            SnapshotItemKind.DocumentType,
            Guid.Parse("33333333-3333-3333-3333-333333333333"),
            "Home",
            logical,
            logicalAlias: "home");

        Assert.DoesNotContain("createDate", item.CanonicalData, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"id\":", item.CanonicalData, StringComparison.Ordinal);
        Assert.Contains("33333333-3333-3333-3333-333333333333", item.CanonicalData, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SensitiveConfiguration_IsRedacted()
    {
        var filter = new SensitiveConfigurationFilter();
        IReadOnlyDictionary<string, object?> filtered = filter.Filter(new Dictionary<string, object?>
        {
            ["maxChars"] = 100,
            ["apiKey"] = "super-secret",
            ["connectionString"] = "Server=.;Password=x",
            ["title"] = "Safe",
        });

        Assert.Equal(100, filtered["maxChars"]);
        Assert.Equal(SensitiveConfigurationFilter.RedactedPlaceholder, filtered["apiKey"]);
        Assert.Equal(SensitiveConfigurationFilter.RedactedPlaceholder, filtered["connectionString"]);
        Assert.Equal("Safe", filtered["title"]);
    }

    [Fact]
    public void IntegrityValidator_DetectsFingerprintTampering()
    {
        SnapshotItem item = SnapshotItemFactory.Create(
            SnapshotItemKind.Language,
            Guid.Parse("44444444-4444-4444-4444-444444444444"),
            "en-US",
            new { isoCode = "en-US", isDefault = true },
            logicalAlias: "en-US");

        var snapshot = new EnvironmentSnapshot(
            Guid.NewGuid(),
            Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc"),
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            [item]);

        var tamperedItem = new SnapshotItem(
            item.Kind,
            item.StableKey,
            item.DisplayName,
            "deadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeefdeadbeef",
            item.Attributes,
            item.ParentIdentity,
            item.CanonicalData,
            item.LogicalAlias);

        var tampered = new EnvironmentSnapshot(
            snapshot.SnapshotId,
            snapshot.EnvironmentId,
            snapshot.CapturedUtc,
            snapshot.SchemaVersion,
            [tamperedItem],
            SnapshotCaptureStatus.Completed,
            stateFingerprint: snapshot.StateFingerprint);

        var validator = new SnapshotIntegrityValidator();
        var environment = new ManagedEnvironment(
            snapshot.EnvironmentId,
            "Test",
            EnvironmentType.Local,
            null,
            true,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);

        SnapshotIntegrityValidator.ValidationResult result = validator.Validate(tampered, environment);
        Assert.False(result.IsValid);
        Assert.Equal("SnapshotIntegrityFailure", result.ErrorCode);
    }

    private static SnapshotItem[] BuildSampleItems(int orderSeed)
    {
        var doc = SnapshotItemFactory.Create(
            SnapshotItemKind.DocumentType,
            Guid.Parse("55555555-5555-5555-5555-555555555555"),
            "Article",
            new { alias = "article", name = "Article", seed = 0 },
            logicalAlias: "article");
        var dataType = SnapshotItemFactory.Create(
            SnapshotItemKind.DataType,
            Guid.Parse("66666666-6666-6666-6666-666666666666"),
            "Textstring",
            new { editorAlias = "Umbraco.TextBox", name = "Textstring" },
            logicalAlias: "Textstring");
        var language = SnapshotItemFactory.Create(
            SnapshotItemKind.Language,
            Guid.Parse("77777777-7777-7777-7777-777777777777"),
            "en-US",
            new { isoCode = "en-US", isDefault = true },
            logicalAlias: "en-US");

        SnapshotItem[] items = [doc, dataType, language];
        if (orderSeed % 2 == 0)
        {
            Array.Reverse(items);
        }

        return items;
    }
}
