using System.Diagnostics;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Drift;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using Xunit;

namespace UMBFY.Umbraco.EnvironmentManager.Tests.Drift;

public sealed class DriftEvaluatorTests
{
    private readonly SnapshotComparisonEngine _comparison = new();
    private readonly DriftEvaluator _evaluator = new();

    [Fact]
    public void Clean_WhenFingerprintsMatch()
    {
        SnapshotItem item = Item(SnapshotItemKind.DocumentType, "documenttype:a", "Article", new { alias = "article", m = true }, "article");
        DriftEvaluationResult result = Evaluate([item], [Clone(item)]);
        Assert.Equal(DriftStatus.Clean, result.Status);
        Assert.Empty(result.Candidates);
    }

    [Fact]
    public void Modified_MapsExpectedCurrentFieldDiff()
    {
        SnapshotItem expected = Item(
            SnapshotItemKind.DocumentType,
            "documenttype:a",
            "Article",
            new { alias = "article", propertyGroups = new object[] { new { alias = "content", properties = new object[] { new { alias = "title", mandatory = true } } } } },
            "article");
        SnapshotItem current = Item(
            SnapshotItemKind.DocumentType,
            "documenttype:a",
            "Article",
            new { alias = "article", propertyGroups = new object[] { new { alias = "content", properties = new object[] { new { alias = "title", mandatory = false } } } } },
            "article");

        DriftEvaluationResult result = Evaluate([expected], [current]);
        Assert.Equal(DriftStatus.Drifted, result.Status);
        DriftFindingCandidate finding = Assert.Single(result.Candidates);
        Assert.Equal(DifferenceState.Modified, finding.DifferenceState);
        Assert.Contains(finding.FieldDifferences, f => f.Path.Contains("mandatory", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("true", finding.FieldDifferences.First(f => f.Path.Contains("mandatory", StringComparison.OrdinalIgnoreCase)).SourceValue, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("false", finding.FieldDifferences.First(f => f.Path.Contains("mandatory", StringComparison.OrdinalIgnoreCase)).TargetValue, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void AddedAndRemoved_InvertComparisonDirection()
    {
        SnapshotItem product = Item(SnapshotItemKind.DocumentType, "documenttype:p", "Product", new { alias = "product" }, "product");
        SnapshotItem legacy = Item(SnapshotItemKind.DocumentType, "documenttype:l", "Legacy", new { alias = "legacy" }, "legacy");

        // Expected has Product; Current has Legacy instead.
        DriftEvaluationResult result = Evaluate([product], [legacy]);
        Assert.Contains(result.Candidates, c => c.DifferenceState == DifferenceState.Removed && c.DisplayName == "Product");
        Assert.Contains(result.Candidates, c => c.DifferenceState == DifferenceState.Added && c.DisplayName == "Legacy");
    }

    [Fact]
    public void Determinism_SameSignaturesRegardlessOfOrder()
    {
        SnapshotItem[] expected =
        [
            Item(SnapshotItemKind.DocumentType, "documenttype:a", "A", new { alias = "a", n = 1 }, "a"),
            Item(SnapshotItemKind.DataType, "datatype:t", "Text", new { editorAlias = "Umbraco.TextBox" }, "Text"),
        ];
        SnapshotItem[] current =
        [
            Item(SnapshotItemKind.DocumentType, "documenttype:a", "A", new { alias = "a", n = 2 }, "a"),
            Item(SnapshotItemKind.DocumentType, "documenttype:b", "B", new { alias = "b" }, "b"),
        ];

        DriftEvaluationResult first = Evaluate(expected, current);
        DriftEvaluationResult second = Evaluate(expected.Reverse().ToArray(), current.Reverse().ToArray());
        Assert.Equal(
            first.Candidates.Select(c => c.Signature).OrderBy(s => s, StringComparer.Ordinal),
            second.Candidates.Select(c => c.Signature).OrderBy(s => s, StringComparer.Ordinal));
        Assert.Equal(first.Status, second.Status);
    }

    [Theory]
    [InlineData(DifferenceState.Removed, SnapshotItemKind.DocumentType, DriftSeverity.High)]
    [InlineData(DifferenceState.Added, SnapshotItemKind.DictionaryItem, DriftSeverity.Low)]
    [InlineData(DifferenceState.Modified, SnapshotItemKind.Template, DriftSeverity.Medium)]
    public void Severity_IsRuleBased(DifferenceState state, SnapshotItemKind kind, DriftSeverity expected)
    {
        var evaluator = new RuleBasedDriftSeverityEvaluator();
        Assert.Equal(expected, evaluator.Evaluate(kind, state, Array.Empty<FieldDifference>()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    [InlineData(1000)]
    public void Performance_EvaluationOverhead(int modifiedCount)
    {
        SnapshotItem[] expected = Enumerable.Range(0, Math.Max(modifiedCount, 1))
            .Select(i => Item(SnapshotItemKind.DocumentType, $"documenttype:{i:D6}", $"T{i}", new { alias = $"t{i}", v = 1 }, $"t{i}"))
            .ToArray();
        SnapshotItem[] current = expected
            .Select((item, i) => i < modifiedCount
                ? Item(item.Kind, item.StableKey, item.DisplayName, new { alias = item.LogicalAlias, v = 2 }, item.LogicalAlias)
                : item)
            .ToArray();

        EnvironmentComparison comparison = Compare(expected, current);
        var sw = Stopwatch.StartNew();
        DriftEvaluationResult result = _evaluator.Evaluate(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            comparison,
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            DateTimeOffset.UtcNow);
        sw.Stop();

        File.WriteAllText(
            Path.Combine(Path.GetTempPath(), $"env04-perf-{modifiedCount}.txt"),
            $"modified={modifiedCount};evalMs={sw.ElapsedMilliseconds};candidates={result.Candidates.Count}");
        Assert.True(sw.ElapsedMilliseconds < 5_000);
    }

    private DriftEvaluationResult Evaluate(IReadOnlyList<SnapshotItem> expected, IReadOnlyList<SnapshotItem> current)
    {
        EnvironmentComparison comparison = Compare(expected, current);
        return _evaluator.Evaluate(
            Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa"),
            comparison,
            Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb"),
            DateTimeOffset.UtcNow);
    }

    private EnvironmentComparison Compare(IReadOnlyList<SnapshotItem> expected, IReadOnlyList<SnapshotItem> current)
    {
        Guid env = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        return _comparison.Compare(
            Snapshot(expected, env),
            Snapshot(current, env),
            createdUtc: DateTimeOffset.Parse("2026-10-07T00:00:00Z"));
    }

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
        new(item.Kind, item.StableKey, item.DisplayName, item.Fingerprint, item.Attributes, item.ParentIdentity, item.CanonicalData, item.LogicalAlias);
}
