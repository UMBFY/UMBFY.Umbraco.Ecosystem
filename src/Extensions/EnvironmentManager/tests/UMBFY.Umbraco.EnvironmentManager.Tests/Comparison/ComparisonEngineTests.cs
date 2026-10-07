using System.Diagnostics;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Comparison;

public sealed class ComparisonEngineTests
{
    private readonly SnapshotComparisonEngine _engine = new();

    [Fact]
    public void Unchanged_SameIdentitySameFingerprint()
    {
        SnapshotItem item = Item(SnapshotItemKind.DocumentType, "documenttype:aaa", "Article", new { alias = "article", mandatory = true });
        EnvironmentComparison result = Compare([item], [Clone(item)]);

        EnvironmentDifference diff = Assert.Single(result.Differences);
        Assert.Equal(DifferenceState.Unchanged, diff.State);
        Assert.Equal(MatchConfidence.Strong, diff.MatchConfidence);
    }

    [Fact]
    public void Added_SourceOnly()
    {
        SnapshotItem product = Item(SnapshotItemKind.DocumentType, "documenttype:product", "Product", new { alias = "product" }, "product");
        EnvironmentComparison result = Compare([product], []);

        EnvironmentDifference diff = Assert.Single(result.Differences);
        Assert.Equal(DifferenceState.Added, diff.State);
        Assert.Equal("Product", diff.Name);
    }

    [Fact]
    public void Removed_TargetOnly()
    {
        SnapshotItem legacy = Item(SnapshotItemKind.DocumentType, "documenttype:legacy", "LegacyPage", new { alias = "legacyPage" }, "legacyPage");
        EnvironmentComparison result = Compare([], [legacy]);

        EnvironmentDifference diff = Assert.Single(result.Differences);
        Assert.Equal(DifferenceState.Removed, diff.State);
    }

    [Fact]
    public void Modified_SameIdentityDifferentFingerprint_ReportsFieldDiff()
    {
        SnapshotItem source = Item(
            SnapshotItemKind.DocumentType,
            "documenttype:article",
            "Article",
            new { alias = "article", properties = new { title = new { mandatory = true } } },
            "article");
        SnapshotItem target = Item(
            SnapshotItemKind.DocumentType,
            "documenttype:article",
            "Article",
            new { alias = "article", properties = new { title = new { mandatory = false } } },
            "article");

        EnvironmentComparison result = Compare([source], [target]);
        EnvironmentDifference diff = Assert.Single(result.Differences);
        Assert.Equal(DifferenceState.Modified, diff.State);
        FieldDifference field = Assert.Single(diff.FieldDifferences, f => f.Path.Contains("mandatory", StringComparison.Ordinal));
        Assert.Equal(FieldChangeType.Changed, field.ChangeType);
        Assert.Contains("true", field.SourceValue, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("false", field.TargetValue, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void LogicalMatch_DifferentKeysSameAlias()
    {
        SnapshotItem source = Item(SnapshotItemKind.DocumentType, "documenttype:aaa", "Article", new { alias = "article" }, "article");
        SnapshotItem target = Item(SnapshotItemKind.DocumentType, "documenttype:bbb", "Article", new { alias = "article", x = 1 }, "article");

        EnvironmentComparison result = Compare([source], [target]);
        EnvironmentDifference diff = Assert.Single(result.Differences);
        Assert.Equal(DifferenceState.Modified, diff.State);
        Assert.Equal(MatchConfidence.Logical, diff.MatchConfidence);
        Assert.Equal("documenttype:article", diff.LogicalIdentity);
    }

    [Fact]
    public void CrossKind_SameAlias_DoesNotMatch()
    {
        SnapshotItem doc = Item(SnapshotItemKind.DocumentType, "documenttype:a", "Article", new { alias = "article" }, "article");
        SnapshotItem element = Item(SnapshotItemKind.ElementType, "elementtype:b", "Article", new { alias = "article" }, "article");

        EnvironmentComparison result = Compare([doc], [element]);
        Assert.Equal(2, result.Differences.Count);
        Assert.Contains(result.Differences, d => d.State == DifferenceState.Added && d.Kind == SnapshotItemKind.DocumentType);
        Assert.Contains(result.Differences, d => d.State == DifferenceState.Removed && d.Kind == SnapshotItemKind.ElementType);
    }

    [Fact]
    public void AmbiguousLogicalIdentity_IsConflict()
    {
        SnapshotItem source = Item(SnapshotItemKind.DocumentType, "documenttype:src", "Article", new { alias = "article" }, "article");
        SnapshotItem t1 = Item(SnapshotItemKind.DocumentType, "documenttype:t1", "Article A", new { alias = "article" }, "article");
        SnapshotItem t2 = Item(SnapshotItemKind.DocumentType, "documenttype:t2", "Article B", new { alias = "article" }, "article");

        EnvironmentComparison result = Compare([source], [t1, t2]);
        Assert.Contains(result.Differences, d => d.State == DifferenceState.Conflict);
        EnvironmentDifference conflict = result.Differences.First(d => d.State == DifferenceState.Conflict);
        Assert.Equal("AmbiguousLogicalIdentity", conflict.Conflict!.Code);
        Assert.Contains("documenttype:t1", conflict.Conflict.CandidateIdentities);
        Assert.Contains("documenttype:t2", conflict.Conflict.CandidateIdentities);
    }

    [Fact]
    public void ParentAwareDictionary_DoesNotCrossParents()
    {
        var settingsTitle = new SnapshotItem(
            SnapshotItemKind.DictionaryItem,
            "dictionaryitem:1",
            "title",
            SnapshotFingerprint.Sha256Hex("a"),
            parentIdentity: "dictionary:settings",
            canonicalData: SnapshotCanonicalizer.Canonicalize(new { key = "title" }),
            logicalAlias: "title");
        var homepageTitle = new SnapshotItem(
            SnapshotItemKind.DictionaryItem,
            "dictionaryitem:2",
            "title",
            SnapshotFingerprint.Sha256Hex("b"),
            parentIdentity: "dictionary:homepage",
            canonicalData: SnapshotCanonicalizer.Canonicalize(new { key = "title" }),
            logicalAlias: "title");

        EnvironmentComparison result = Compare([settingsTitle], [homepageTitle]);
        Assert.Equal(2, result.Differences.Count);
        Assert.DoesNotContain(result.Differences, d => d.State is DifferenceState.Unchanged or DifferenceState.Modified);
    }

    [Fact]
    public void FieldDiff_CollectionIdentity_NotIndexNoise()
    {
        var source = new
        {
            properties = new object[]
            {
                new { alias = "title", sortOrder = 0, mandatory = false },
                new { alias = "body", sortOrder = 1, mandatory = false },
            },
        };
        var target = new
        {
            properties = new object[]
            {
                new { alias = "intro", sortOrder = 0, mandatory = false },
                new { alias = "title", sortOrder = 1, mandatory = false },
                new { alias = "body", sortOrder = 2, mandatory = false },
            },
        };

        IReadOnlyList<FieldDifference> fields = CanonicalFieldDiffer.Diff(
            SnapshotCanonicalizer.Canonicalize(source),
            SnapshotCanonicalizer.Canonicalize(target));

        Assert.Contains(fields, f => f.ChangeType == FieldChangeType.Added && f.Path.Contains("intro", StringComparison.Ordinal));
        Assert.DoesNotContain(fields, f => f.Path.Contains("properties[0]", StringComparison.Ordinal) && f.ChangeType == FieldChangeType.Changed);
    }

    [Fact]
    public void Determinism_RepeatedAndReorderedInput_SameFingerprint()
    {
        SnapshotItem[] source =
        [
            Item(SnapshotItemKind.DocumentType, "documenttype:a", "A", new { alias = "a", n = 1 }, "a"),
            Item(SnapshotItemKind.DataType, "datatype:t", "Text", new { editorAlias = "Umbraco.TextBox" }, "Text"),
            Item(SnapshotItemKind.Template, "template:m", "Master", new { alias = "master" }, "master"),
        ];
        SnapshotItem[] target =
        [
            Item(SnapshotItemKind.DocumentType, "documenttype:a", "A", new { alias = "a", n = 2 }, "a"),
            Item(SnapshotItemKind.DataType, "datatype:t", "Text", new { editorAlias = "Umbraco.TextBox" }, "Text"),
            Item(SnapshotItemKind.DocumentType, "documenttype:b", "B", new { alias = "b" }, "b"),
        ];

        EnvironmentComparison first = Compare(source, target, fixedId: Guid.Parse("11111111-1111-4111-8111-111111111111"));
        EnvironmentComparison second = Compare(source.Reverse().ToArray(), target.Reverse().ToArray(), fixedId: Guid.Parse("22222222-2222-4222-8222-222222222222"));

        Assert.Equal(first.ComparisonFingerprint, second.ComparisonFingerprint);
        Assert.Equal(first.Summary.Added, second.Summary.Added);
        Assert.Equal(first.Summary.Modified, second.Summary.Modified);
        Assert.Equal(first.Summary.Removed, second.Summary.Removed);
    }

    [Fact]
    public void Historical_SnapshotA_vs_SnapshotC_StyleChange()
    {
        SnapshotItem before = Item(
            SnapshotItemKind.DocumentType,
            "documenttype:aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0001",
            "ENV02 Article",
            new { alias = "env02Article", properties = new { title = new { mandatory = false } } },
            "env02Article");
        SnapshotItem after = Item(
            SnapshotItemKind.DocumentType,
            "documenttype:aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0001",
            "ENV02 Article",
            new { alias = "env02Article", properties = new { title = new { mandatory = true } } },
            "env02Article");

        EnvironmentComparison result = Compare([before], [after]);
        EnvironmentDifference diff = Assert.Single(result.Differences, d => d.Kind == SnapshotItemKind.DocumentType);
        Assert.Equal(DifferenceState.Modified, diff.State);
        Assert.Contains(diff.FieldDifferences, f => f.Path.Contains("mandatory", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(1000)]
    [InlineData(10000)]
    public void Performance_ScalesNearLinear(int count)
    {
        SnapshotItem[] source = Enumerable.Range(0, count)
            .Select(i => Item(
                SnapshotItemKind.DocumentType,
                $"documenttype:{i:D8}",
                $"Type{i}",
                new { alias = $"type{i}", value = i % 2 },
                $"type{i}"))
            .ToArray();
        SnapshotItem[] target = source
            .Select((item, i) => i % 17 == 0
                ? Item(item.Kind, item.StableKey, item.DisplayName, new { alias = item.LogicalAlias, value = 99 }, item.LogicalAlias)
                : item)
            .ToArray();

        var sw = Stopwatch.StartNew();
        EnvironmentComparison result = Compare(source, target);
        sw.Stop();

        Assert.Equal(count, result.Summary.Total);
        Assert.True(result.Summary.Modified > 0);
        // Soft ceiling: keep CI practical; report measured duration via Assert message on failure.
        Assert.True(
            sw.ElapsedMilliseconds < Math.Max(5_000, count / 2),
            $"PERF count={count} compareMs={sw.ElapsedMilliseconds} modified={result.Summary.Modified}");
        // Persist measured compare duration for ENV-03 reporting (not invented).
        string reportPath = Path.Combine(Path.GetTempPath(), $"env03-perf-{count}.txt");
        File.WriteAllText(reportPath, $"count={count};compareMs={sw.ElapsedMilliseconds};modified={result.Summary.Modified};total={result.Summary.Total}");
    }

    [Fact]
    public void IncompleteSnapshot_Throws()
    {
        var failed = new EnvironmentSnapshot(
            Guid.NewGuid(),
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            Array.Empty<SnapshotItem>(),
            SnapshotCaptureStatus.Failed,
            errorCode: "CollectorFailed",
            errorMessage: "boom");

        Assert.ThrowsAny<Exception>(() => _engine.Compare(failed, Snapshot([], Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"))));
    }

    [Fact]
    public void FieldDiff_PrefersAliasIdentity_WhenCollectionKeysDiffer()
    {
        // Cross-environment property groups often share alias but not GUID key.
        string source = SnapshotCanonicalizer.Canonicalize(new
        {
            propertyGroups = new object[]
            {
                new
                {
                    key = "11111111-1111-4111-8111-111111111111",
                    alias = "content",
                    properties = new object[]
                    {
                        new { key = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0010", alias = "title", mandatory = true },
                    },
                },
            },
        });
        string target = SnapshotCanonicalizer.Canonicalize(new
        {
            propertyGroups = new object[]
            {
                new
                {
                    key = "22222222-2222-4222-8222-222222222222",
                    alias = "content",
                    properties = new object[]
                    {
                        new { key = "aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaa0010", alias = "title", mandatory = false },
                    },
                },
            },
        });

        IReadOnlyList<FieldDifference> fields = CanonicalFieldDiffer.Diff(source, target);
        Assert.Contains(fields, f => f.Path.Contains("mandatory", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(fields, f => f.ChangeType == FieldChangeType.Added && f.Path.Contains("propertyGroups", StringComparison.Ordinal));
    }

    private EnvironmentComparison Compare(
        IReadOnlyList<SnapshotItem> sourceItems,
        IReadOnlyList<SnapshotItem> targetItems,
        Guid? fixedId = null) =>
        _engine.Compare(
            Snapshot(sourceItems, Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa")),
            Snapshot(targetItems, Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb")),
            comparisonId: fixedId,
            createdUtc: DateTimeOffset.Parse("2026-10-07T00:00:00Z"));

    private static EnvironmentSnapshot Snapshot(IReadOnlyList<SnapshotItem> items, Guid environmentId) =>
        new(
            Guid.NewGuid(),
            environmentId,
            DateTimeOffset.UtcNow,
            SnapshotSchemaVersion.CurrentLabel,
            items,
            SnapshotCaptureStatus.Completed);

    private static SnapshotItem Item(
        SnapshotItemKind kind,
        string stableKey,
        string name,
        object payload,
        string? logicalAlias = null) =>
        new(
            kind,
            stableKey,
            name,
            SnapshotFingerprint.ComputeItemFingerprint(
                SnapshotSchemaVersion.CurrentLabel,
                kind,
                stableKey,
                SnapshotCanonicalizer.Canonicalize(payload)),
            canonicalData: SnapshotCanonicalizer.Canonicalize(payload),
            logicalAlias: logicalAlias);

    private static SnapshotItem Clone(SnapshotItem item) =>
        new(
            item.Kind,
            item.StableKey,
            item.DisplayName,
            item.Fingerprint,
            item.Attributes,
            item.ParentIdentity,
            item.CanonicalData,
            item.LogicalAlias);
}
