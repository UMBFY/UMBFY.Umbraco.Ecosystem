using System.Security.Cryptography;
using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Comparison;
using UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;
using UMBFY.Umbraco.EnvironmentManager.Domain.Impact;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Planning;

/// <summary>
/// Pure promotion planner over ENV-03 comparison + ENV-05 dependencies + ENV-06 impact.
/// Does not query Umbraco, HTTP, or persistence. Does not execute mutations.
/// </summary>
public sealed class PromotionPlanEngine
{
    private readonly PromotionPlanPolicy _policy;

    public PromotionPlanEngine(PromotionPlanPolicy? policy = null)
    {
        _policy = policy ?? PromotionPlanPolicy.Default;
    }

    public PromotionPlan CreatePlan(
        EnvironmentComparison comparison,
        DependencyAnalysis dependencyAnalysis,
        ImpactAnalysis impactAnalysis,
        PlanSelection selection,
        Guid? planId = null,
        DateTimeOffset? createdUtc = null,
        string? createdBy = null,
        DependencyAnalysis? targetDependencyAnalysis = null)
    {
        Ensure.NotNull(comparison, nameof(comparison));
        Ensure.NotNull(dependencyAnalysis, nameof(dependencyAnalysis));
        Ensure.NotNull(impactAnalysis, nameof(impactAnalysis));
        Ensure.NotNull(selection, nameof(selection));

        if (comparison.SourceEnvironmentId == comparison.TargetEnvironmentId)
        {
            throw new InvalidOperationException("Source and target environments must differ.");
        }

        var blockers = new List<PlanBlocker>();
        var warnings = new List<PlanWarning>();

        if (impactAnalysis.Summary.PlanningReadiness == PlanningReadiness.Blocked
            && selection.Mode == PlanSelectionMode.All)
        {
            foreach (ImpactFinding finding in impactAnalysis.Findings.Where(f => f.BlocksAutomaticPlanning))
            {
                blockers.Add(new PlanBlocker(
                    "ImpactBlocking",
                    finding.Reasons.FirstOrDefault() ?? "ENV-06 blocking finding prevents planning.",
                    finding.DifferenceStableKey,
                    string.Join("; ", finding.Evidence.Take(5))));
            }
        }

        Dictionary<string, EnvironmentDifference> differences = comparison.Differences
            .Where(d => d.State is not DifferenceState.Unchanged)
            .GroupBy(d => d.StableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        Dictionary<string, ImpactFinding> findingsByKey = impactAnalysis.Findings
            .GroupBy(f => f.DifferenceStableKey, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);

        // Source graph for create/update ordering; target graph for delete ordering / unsafe-delete.
        var sourceGraph = new DependencyGraph(dependencyAnalysis.Nodes, dependencyAnalysis.Edges);
        DependencyGraph graph = sourceGraph;
        if (targetDependencyAnalysis is not null)
        {
            var mergedNodes = dependencyAnalysis.Nodes
                .Concat(targetDependencyAnalysis.Nodes)
                .GroupBy(n => n.StableKey, StringComparer.Ordinal)
                .Select(g => g.First())
                .ToArray();
            var mergedEdges = dependencyAnalysis.Edges
                .Concat(targetDependencyAnalysis.Edges)
                .GroupBy(e => $"{e.FromStableKey}|{e.ToStableKey}|{(int)e.Type}|{e.EvidencePath}", StringComparer.Ordinal)
                .Select(g => g.First())
                .ToArray();
            graph = new DependencyGraph(mergedNodes, mergedEdges);
        }

        // Seed selection
        var selected = new Dictionary<string, SelectionReason>(StringComparer.Ordinal);
        if (selection.Mode == PlanSelectionMode.All)
        {
            foreach (string key in differences.Keys.OrderBy(k => k, StringComparer.Ordinal))
            {
                selected[key] = SelectionReason.FullComparison;
            }
        }
        else
        {
            foreach (string key in selection.DifferenceStableKeys)
            {
                if (!differences.ContainsKey(key))
                {
                    blockers.Add(new PlanBlocker(
                        "UnknownSelection",
                        $"Selected difference '{key}' is not present in the comparison mutation set.",
                        key));
                    continue;
                }

                selected[key] = SelectionReason.UserSelected;
            }
        }

        // Required dependency closure (Added/Modified accompanying from same comparison)
        if (_policy.AutoIncludeRequiredAccompanyingChanges)
        {
            CloseRequiredDependencies(selected, differences, dependencyAnalysis, graph, blockers);
        }
        else
        {
            ValidateRequiredDependenciesPresent(selected, differences, dependencyAnalysis, blockers);
        }

        // Conflict / Unknown never become mutation steps
        foreach (string key in selected.Keys.ToArray())
        {
            EnvironmentDifference difference = differences[key];
            if (difference.State == DifferenceState.Conflict)
            {
                blockers.Add(new PlanBlocker(
                    "Conflict",
                    "Identity resolution is ambiguous; cannot plan a safe mutation step.",
                    key,
                    difference.Conflict?.Code));
                selected.Remove(key);
            }
            else if (difference.State == DifferenceState.Unknown)
            {
                blockers.Add(new PlanBlocker(
                    "UnknownState",
                    "Difference state is Unknown; cannot plan a safe mutation step.",
                    key,
                    difference.UnknownReasonCode));
                selected.Remove(key);
            }
        }

        // Unsafe delete: deleting X while unselected dependent still depends on X in projected state
        DetectUnsafeDeletes(selected, differences, graph, blockers);

        // Cycles among selected Create/Update edges
        DetectOrderingCycles(selected, differences, graph, dependencyAnalysis, blockers);

        // Preserve ENV-06 advisory warnings for selected items
        foreach (var kv in selected.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            if (!findingsByKey.TryGetValue(kv.Key, out ImpactFinding? finding))
            {
                continue;
            }

            if (finding.BlocksAutomaticPlanning && selection.Mode == PlanSelectionMode.Selected)
            {
                blockers.Add(new PlanBlocker(
                    "ImpactBlocking",
                    finding.Reasons.FirstOrDefault() ?? "ENV-06 blocking finding for selected change.",
                    finding.DifferenceStableKey,
                    string.Join("; ", finding.Evidence.Take(5))));
            }

            if (finding.RiskLevel is ImpactRiskLevel.Medium or ImpactRiskLevel.High or ImpactRiskLevel.Critical
                || finding.Disposition == ImpactDisposition.Advisory && finding.RiskScore >= 40)
            {
                warnings.Add(new PlanWarning(
                    "ImpactAdvisory",
                    finding.Reasons.FirstOrDefault() ?? $"{finding.DisplayName} risk {finding.RiskLevel}.",
                    finding.RiskLevel,
                    finding.DifferenceStableKey,
                    finding.Id,
                    string.Join("; ", finding.Evidence.Take(5))));
            }
        }

        // Deduplicate blockers/warnings
        blockers = DeduplicateBlockers(blockers);
        warnings = DeduplicateWarnings(warnings);

        var projected = new ProjectedPlanState(comparison, selected.Keys);
        IReadOnlyList<PromotionStep> steps = blockers.Count > 0
            ? Array.Empty<PromotionStep>()
            : BuildOrderedSteps(selected, differences, findingsByKey, graph, projected);

        PlanStatus status = blockers.Count > 0
            ? PlanStatus.Blocked
            : impactAnalysis.Summary.PlanningReadiness == PlanningReadiness.ReadyWithWarnings || warnings.Count > 0
                ? PlanStatus.Ready
                : PlanStatus.Ready;

        // If ENV-06 was Blocked for full comparison, force Blocked even if we cleared selection somehow
        if (impactAnalysis.Summary.PlanningReadiness == PlanningReadiness.Blocked && selection.Mode == PlanSelectionMode.All)
        {
            status = PlanStatus.Blocked;
            steps = Array.Empty<PromotionStep>();
        }

        PlanSummary summary = BuildSummary(steps, warnings, blockers, selected);
        string planFingerprint = PlanFingerprint.ComputePlan(
            PromotionPlanSchemaVersion.CurrentLabel,
            _policy.PolicyVersion,
            comparison.SourceSnapshotFingerprint,
            comparison.TargetSnapshotFingerprint,
            comparison.ComparisonFingerprint,
            dependencyAnalysis.GraphFingerprint,
            impactAnalysis.ImpactFingerprint,
            selection,
            steps,
            blockers,
            warnings);

        return new PromotionPlan(
            planId ?? Guid.NewGuid(),
            comparison.SourceEnvironmentId,
            comparison.TargetEnvironmentId,
            comparison.SourceSnapshotId,
            comparison.TargetSnapshotId,
            comparison.Id,
            dependencyAnalysis.Id,
            impactAnalysis.Id,
            createdUtc ?? DateTimeOffset.UtcNow,
            createdBy,
            PromotionPlanSchemaVersion.CurrentLabel,
            _policy.PolicyVersion,
            status,
            impactAnalysis.Summary.PlanningReadiness,
            selection,
            comparison.SourceSnapshotFingerprint,
            comparison.TargetSnapshotFingerprint,
            comparison.ComparisonFingerprint,
            dependencyAnalysis.GraphFingerprint,
            impactAnalysis.ImpactFingerprint,
            planFingerprint,
            steps,
            warnings,
            blockers,
            summary,
            projected.Descriptor());
    }

    private void CloseRequiredDependencies(
        Dictionary<string, SelectionReason> selected,
        Dictionary<string, EnvironmentDifference> differences,
        DependencyAnalysis dependencyAnalysis,
        DependencyGraph graph,
        List<PlanBlocker> blockers)
    {
        var queue = new Queue<string>(selected.Keys.OrderBy(k => k, StringComparer.Ordinal));
        int depth = 0;
        while (queue.Count > 0 && depth < _policy.MaxClosureDepth)
        {
            depth++;
            int count = queue.Count;
            for (int i = 0; i < count; i++)
            {
                string key = queue.Dequeue();
                if (!differences.TryGetValue(key, out EnvironmentDifference? difference))
                {
                    continue;
                }

                if (difference.State is not (DifferenceState.Added or DifferenceState.Modified))
                {
                    continue;
                }

                string fromKey = difference.Source?.StableKey ?? key;
                foreach (DependencyEdge edge in graph.GetDependencies(fromKey)
                             .Where(e => e.Requirement == DependencyRequirement.Required)
                             .OrderBy(e => e.ToStableKey, StringComparer.Ordinal))
                {
                    // Prefer accompanying Added change in comparison
                    EnvironmentDifference? accompanying = differences.Values.FirstOrDefault(d =>
                        d.State == DifferenceState.Added &&
                        (string.Equals(d.StableKey, edge.ToStableKey, StringComparison.Ordinal)
                         || string.Equals(d.SourceIdentity, edge.ToStableKey, StringComparison.Ordinal)
                         || (!string.Equals(edge.ToDisplayName, null, StringComparison.Ordinal)
                             && string.Equals(d.Name, edge.ToDisplayName, StringComparison.OrdinalIgnoreCase))));

                    // Also match missing-dependency overlay satisfaction
                    MissingDependency? missing = dependencyAnalysis.MissingDependencies.FirstOrDefault(m =>
                        string.Equals(m.RequiredByStableKey, fromKey, StringComparison.Ordinal) &&
                        string.Equals(m.MissingStableKey, edge.ToStableKey, StringComparison.Ordinal));

                    if (accompanying is null && missing is not null)
                    {
                        accompanying = differences.Values.FirstOrDefault(d =>
                            d.State == DifferenceState.Added &&
                            (string.Equals(d.StableKey, missing.MissingStableKey, StringComparison.Ordinal)
                             || (!string.IsNullOrWhiteSpace(missing.MissingLogicalIdentity)
                                 && string.Equals(d.LogicalIdentity, missing.MissingLogicalIdentity, StringComparison.OrdinalIgnoreCase))
                             || (!string.IsNullOrWhiteSpace(missing.MissingDisplayName)
                                 && string.Equals(d.Name, missing.MissingDisplayName, StringComparison.OrdinalIgnoreCase))));
                    }

                    if (accompanying is not null)
                    {
                        if (!selected.ContainsKey(accompanying.StableKey))
                        {
                            selected[accompanying.StableKey] = SelectionReason.RequiredDependency;
                            queue.Enqueue(accompanying.StableKey);
                        }
                    }
                }
            }
        }

        // After closure, any remaining required missing deps without accompanying selection are blockers.
        foreach (string key in selected.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            if (!differences.TryGetValue(key, out EnvironmentDifference? difference)
                || difference.State is not (DifferenceState.Added or DifferenceState.Modified))
            {
                continue;
            }

            string fromKey = difference.Source?.StableKey ?? key;
            foreach (MissingDependency missing in dependencyAnalysis.MissingDependencies
                         .Where(m =>
                             string.Equals(m.RequiredByStableKey, fromKey, StringComparison.Ordinal) &&
                             m.Requirement == DependencyRequirement.Required)
                         .OrderBy(m => m.MissingStableKey, StringComparer.Ordinal))
            {
                bool supplied = selected.Keys.Any(s =>
                    differences.TryGetValue(s, out EnvironmentDifference? d) &&
                    d.State == DifferenceState.Added &&
                    (string.Equals(d.StableKey, missing.MissingStableKey, StringComparison.Ordinal)
                     || string.Equals(d.SourceIdentity, missing.MissingStableKey, StringComparison.Ordinal)
                     || (!string.IsNullOrWhiteSpace(missing.MissingLogicalIdentity)
                         && string.Equals(d.LogicalIdentity, missing.MissingLogicalIdentity, StringComparison.OrdinalIgnoreCase))
                     || (!string.IsNullOrWhiteSpace(missing.MissingDisplayName)
                         && string.Equals(d.Name, missing.MissingDisplayName, StringComparison.OrdinalIgnoreCase))));

                if (!supplied)
                {
                    blockers.Add(new PlanBlocker(
                        "RequiredDependencyMissing",
                        $"Required dependency '{missing.MissingDisplayName ?? missing.MissingStableKey}' is missing from target and not included as an accompanying change.",
                        key,
                        missing.EvidencePath));
                }
            }
        }
    }

    private static void ValidateRequiredDependenciesPresent(
        Dictionary<string, SelectionReason> selected,
        Dictionary<string, EnvironmentDifference> differences,
        DependencyAnalysis dependencyAnalysis,
        List<PlanBlocker> blockers)
    {
        foreach (string key in selected.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            foreach (MissingDependency missing in dependencyAnalysis.MissingDependencies
                         .Where(m => string.Equals(m.RequiredByStableKey, differences[key].Source?.StableKey ?? key, StringComparison.Ordinal)
                                     && m.Requirement == DependencyRequirement.Required))
            {
                bool supplied = selected.Keys.Any(s =>
                    string.Equals(s, missing.MissingStableKey, StringComparison.Ordinal) ||
                    (differences.TryGetValue(s, out EnvironmentDifference? d)
                     && d.State == DifferenceState.Added
                     && (string.Equals(d.StableKey, missing.MissingStableKey, StringComparison.Ordinal)
                         || string.Equals(d.Name, missing.MissingDisplayName, StringComparison.OrdinalIgnoreCase))));
                if (!supplied)
                {
                    blockers.Add(new PlanBlocker(
                        "RequiredDependencyMissing",
                        $"Required dependency '{missing.MissingDisplayName ?? missing.MissingStableKey}' is not included in the selection.",
                        key,
                        missing.EvidencePath));
                }
            }
        }
    }

    private static void DetectUnsafeDeletes(
        Dictionary<string, SelectionReason> selected,
        Dictionary<string, EnvironmentDifference> differences,
        DependencyGraph graph,
        List<PlanBlocker> blockers)
    {
        foreach (var kv in selected.Where(s => differences[s.Key].State == DifferenceState.Removed)
                     .OrderBy(s => s.Key, StringComparer.Ordinal))
        {
            EnvironmentDifference deleted = differences[kv.Key];
            string deletedKey = deleted.Target?.StableKey ?? deleted.StableKey;

            // Alternate composition keys
            var lookupKeys = new List<string> { deletedKey, deleted.StableKey };
            if (TryParseTrailingGuid(deletedKey, out Guid guid))
            {
                lookupKeys.Add(SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.ElementType, guid));
                lookupKeys.Add(SnapshotItemFactory.BuildKeyIdentity(SnapshotItemKind.DocumentType, guid));
            }

            foreach (string lookup in lookupKeys.Distinct(StringComparer.Ordinal))
            {
                foreach (DependencyEdge edge in graph.GetDependents(lookup)
                             .OrderBy(e => e.FromStableKey, StringComparer.Ordinal))
                {
                    string dependent = edge.FromStableKey;
                    // Is dependent also being deleted?
                    bool dependentDeleted = selected.Keys.Any(s =>
                        differences[s].State == DifferenceState.Removed &&
                        (string.Equals(differences[s].Target?.StableKey, dependent, StringComparison.Ordinal)
                         || string.Equals(differences[s].StableKey, dependent, StringComparison.Ordinal)));

                    // Is dependent being updated in a way that removes the dependency? V1: only safe if deleted or not present in target projection as dependent
                    if (!dependentDeleted)
                    {
                        // Remaining dependent that still exists on target (Unchanged/Modified/not selected Removed)
                        bool dependentRemainsOnTarget = differences.Values.Any(d =>
                            (string.Equals(d.Target?.StableKey, dependent, StringComparison.Ordinal)
                             || string.Equals(d.Source?.StableKey, dependent, StringComparison.Ordinal)
                             || string.Equals(d.StableKey, dependent, StringComparison.Ordinal))
                            && d.State is DifferenceState.Unchanged or DifferenceState.Modified or DifferenceState.Added);

                        // Also: if dependent only in graph as fromKey and is Unchanged (not in differences dict)
                        // Graph node existence implies it was on source; for target-side remaining, Removed of deleted while dependent not selected is unsafe when dependent is not also Removed
                        if (!dependentRemainsOnTarget)
                        {
                            // Dependent may be unchanged and excluded from differences dict — treat graph dependents as remaining unless selected for delete
                            dependentRemainsOnTarget = graph.TryGetNode(dependent, out _) && !dependentDeleted;
                        }

                        if (dependentRemainsOnTarget)
                        {
                            blockers.Add(new PlanBlocker(
                                "UnsafeDelete",
                                $"Cannot delete '{deleted.Name}' while dependent '{dependent}' remains and is not also selected for deletion.",
                                deleted.StableKey,
                                edge.EvidencePath));
                        }
                    }
                }
            }
        }
    }

    private static void DetectOrderingCycles(
        Dictionary<string, SelectionReason> selected,
        Dictionary<string, EnvironmentDifference> differences,
        DependencyGraph graph,
        DependencyAnalysis dependencyAnalysis,
        List<PlanBlocker> blockers)
    {
        // Only Create/Update edges among selected form ordering constraints that can cycle
        var createUpdateKeys = selected.Keys
            .Where(k => differences[k].State is DifferenceState.Added or DifferenceState.Modified)
            .Select(k => differences[k].Source?.StableKey ?? k)
            .ToHashSet(StringComparer.Ordinal);

        if (createUpdateKeys.Count == 0)
        {
            return;
        }

        foreach (DependencyCycle cycle in dependencyAnalysis.Cycles)
        {
            if (cycle.Path.Count(p => createUpdateKeys.Contains(p)) >= 2)
            {
                blockers.Add(new PlanBlocker(
                    "DependencyCycle",
                    "Selected dependency graph contains a cycle that prevents safe ordering.",
                    cycle.Path.FirstOrDefault(),
                    string.Join(" → ", cycle.Path)));
            }
        }
    }

    private IReadOnlyList<PromotionStep> BuildOrderedSteps(
        Dictionary<string, SelectionReason> selected,
        Dictionary<string, EnvironmentDifference> differences,
        Dictionary<string, ImpactFinding> findingsByKey,
        DependencyGraph graph,
        ProjectedPlanState projected)
    {
        // Build draft steps (unordered)
        var drafts = new List<DraftStep>();
        foreach (var kv in selected.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            EnvironmentDifference difference = differences[kv.Key];
            PlanOperation op = difference.State switch
            {
                DifferenceState.Added => PlanOperation.Create,
                DifferenceState.Modified => PlanOperation.Update,
                DifferenceState.Removed => PlanOperation.Delete,
                _ => PlanOperation.NoOp,
            };
            if (op == PlanOperation.NoOp)
            {
                continue;
            }

            findingsByKey.TryGetValue(kv.Key, out ImpactFinding? finding);
            bool destructive = op == PlanOperation.Delete
                               || (finding?.DestructiveChanges.Count ?? 0) > 0
                               || finding?.ChangeNature == ChangeNature.Destructive;

            drafts.Add(new DraftStep(
                kv.Key,
                op,
                difference,
                finding,
                kv.Value,
                destructive));
        }

        // Ordering edges: Create/Update A before B if B depends on A
        // Delete: dependent before dependency
        var before = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal); // key -> must come before these
        var indegree = drafts.ToDictionary(d => d.StableKey, _ => 0, StringComparer.Ordinal);

        foreach (DraftStep draft in drafts)
        {
            before[draft.StableKey] = new HashSet<string>(StringComparer.Ordinal);
        }

        foreach (DraftStep a in drafts)
        {
            foreach (DraftStep b in drafts)
            {
                if (string.Equals(a.StableKey, b.StableKey, StringComparison.Ordinal))
                {
                    continue;
                }

                string aItem = ItemKey(a.Difference);
                string bItem = ItemKey(b.Difference);

                if (a.Operation is PlanOperation.Create or PlanOperation.Update
                    && b.Operation is PlanOperation.Create or PlanOperation.Update)
                {
                    // If B depends on A, A before B
                    if (DependsOn(graph, bItem, aItem) || DependsOn(graph, ItemKey(b.Difference), a.StableKey)
                        || DependsOn(graph, b.Difference.Source?.StableKey ?? b.StableKey, a.Difference.Source?.StableKey ?? a.StableKey))
                    {
                        if (before[a.StableKey].Add(b.StableKey))
                        {
                            indegree[b.StableKey]++;
                        }
                    }
                }

                if (a.Operation == PlanOperation.Delete && b.Operation == PlanOperation.Delete)
                {
                    // If A depends on B, A before B (delete dependent first)
                    if (DependsOn(graph, aItem, bItem)
                        || DependsOn(graph, a.Difference.Target?.StableKey ?? a.StableKey, b.Difference.Target?.StableKey ?? b.StableKey))
                    {
                        if (before[a.StableKey].Add(b.StableKey))
                        {
                            indegree[b.StableKey]++;
                        }
                    }
                }

                // Create dependency before Update that needs it
                if (a.Operation == PlanOperation.Create && b.Operation == PlanOperation.Update)
                {
                    if (DependsOn(graph, b.Difference.Source?.StableKey ?? b.StableKey, a.Difference.Source?.StableKey ?? a.StableKey)
                        || DependsOn(graph, ItemKey(b.Difference), ItemKey(a.Difference)))
                    {
                        if (before[a.StableKey].Add(b.StableKey))
                        {
                            indegree[b.StableKey]++;
                        }
                    }
                }
            }
        }

        // Kahn with deterministic tie-break: operation precedence then stable key
        var ready = new SortedSet<DraftStep>(Comparer<DraftStep>.Create((x, y) =>
        {
            int op = _policy.OperationPrecedence(x.Operation).CompareTo(_policy.OperationPrecedence(y.Operation));
            if (op != 0)
            {
                return op;
            }

            return string.Compare(x.StableKey, y.StableKey, StringComparison.Ordinal);
        }));

        foreach (DraftStep d in drafts.Where(d => indegree[d.StableKey] == 0))
        {
            ready.Add(d);
        }

        var ordered = new List<DraftStep>();
        while (ready.Count > 0)
        {
            DraftStep next = ready.Min!;
            ready.Remove(next);
            ordered.Add(next);
            foreach (string succ in before[next.StableKey].OrderBy(s => s, StringComparer.Ordinal))
            {
                indegree[succ]--;
                if (indegree[succ] == 0)
                {
                    ready.Add(drafts.First(d => d.StableKey == succ));
                }
            }
        }

        if (ordered.Count != drafts.Count)
        {
            // Cycle fallback — should have been blocked; sort remaining deterministically
            foreach (DraftStep left in drafts.Where(d => !ordered.Contains(d))
                         .OrderBy(d => _policy.OperationPrecedence(d.Operation))
                         .ThenBy(d => d.StableKey, StringComparer.Ordinal))
            {
                ordered.Add(left);
            }
        }

        var steps = new List<PromotionStep>();
        for (int i = 0; i < ordered.Count && i < _policy.MaxSteps; i++)
        {
            DraftStep draft = ordered[i];
            EnvironmentDifference diff = draft.Difference;
            ImpactFinding? finding = draft.Finding;
            int riskScore = finding?.RiskScore ?? (draft.Operation == PlanOperation.Delete ? 30 : draft.Operation == PlanOperation.Update ? 20 : 10);
            ImpactRiskLevel riskLevel = finding?.RiskLevel ?? ImpactRiskPolicy.Default.LevelForScore(riskScore);

            var depKeys = before
                .Where(kv => kv.Value.Contains(draft.StableKey))
                .Select(kv => kv.Key)
                .OrderBy(k => k, StringComparer.Ordinal)
                .ToArray();

            IReadOnlyList<StepCondition> pre = BuildPreconditions(draft, projected);
            IReadOnlyList<StepCondition> post = BuildPostconditions(draft);
            string fingerprint = PlanFingerprint.ComputeStep(
                draft.Operation,
                draft.StableKey,
                diff.SourceIdentity,
                diff.TargetIdentity,
                draft.Reason,
                draft.Destructive,
                riskScore,
                pre,
                post,
                depKeys);

            string inclusion = draft.Reason switch
            {
                SelectionReason.UserSelected => "Selected by you.",
                SelectionReason.RequiredDependency => "Automatically included because a selected change requires it.",
                SelectionReason.FullComparison => "Included from full comparison.",
                _ => "Included in plan.",
            };

            steps.Add(new PromotionStep(
                CreateDeterministicId(diff.StableKey, draft.Operation, i + 1),
                i + 1,
                draft.Operation,
                diff.Kind,
                draft.StableKey,
                diff.Name,
                diff.SourceIdentity,
                diff.TargetIdentity,
                diff.LogicalIdentity,
                draft.Reason,
                depKeys,
                riskLevel,
                riskScore,
                draft.Destructive,
                finding?.Id,
                pre,
                post,
                (finding?.Evidence ?? Array.Empty<string>()).ToArray(),
                fingerprint,
                RequiredCapabilityFor(draft.Operation, diff.Kind),
                inclusion));
        }

        return steps;
    }

    private static IReadOnlyList<StepCondition> BuildPreconditions(DraftStep draft, ProjectedPlanState projected)
    {
        var list = new List<StepCondition>
        {
            new("TargetIdentityMatch", "Target environment identity must match the plan baseline."),
            new("TargetSnapshotFresh", "Target snapshot fingerprint must still match the plan baseline."),
        };

        EnvironmentDifference diff = draft.Difference;
        switch (draft.Operation)
        {
            case PlanOperation.Create:
                list.Add(new StepCondition(
                    "TargetItemAbsent",
                    "Expected target item is absent before create.",
                    diff.SourceIdentity ?? diff.StableKey));
                break;
            case PlanOperation.Update:
                list.Add(new StepCondition(
                    "ExpectedTargetFingerprint",
                    $"Expected target fingerprint before update: {diff.TargetFingerprint ?? "(unknown)"}.",
                    diff.TargetFingerprint));
                break;
            case PlanOperation.Delete:
                list.Add(new StepCondition(
                    "ExpectedTargetFingerprint",
                    $"Expected target fingerprint before delete: {diff.TargetFingerprint ?? "(unknown)"}.",
                    diff.TargetFingerprint));
                list.Add(new StepCondition(
                    "DependentSafety",
                    "No remaining unselected dependents reference this item.",
                    diff.TargetIdentity ?? diff.StableKey));
                break;
        }

        return list;
    }

    private static IReadOnlyList<StepCondition> BuildPostconditions(DraftStep draft)
    {
        EnvironmentDifference diff = draft.Difference;
        return draft.Operation switch
        {
            PlanOperation.Create =>
            [
                new StepCondition("ItemExists", "Logical item exists on target after create.", diff.SourceIdentity ?? diff.StableKey),
                new StepCondition("SemanticStateMatchesSource", "Target semantic state matches source.", diff.SourceFingerprint),
            ],
            PlanOperation.Update =>
            [
                new StepCondition("SemanticStateMatchesSource", "Target semantic state matches source.", diff.SourceFingerprint),
            ],
            PlanOperation.Delete =>
            [
                new StepCondition("ItemAbsent", "Logical item is absent on target after delete.", diff.TargetIdentity ?? diff.StableKey),
            ],
            _ => Array.Empty<StepCondition>(),
        };
    }

    private static string RequiredCapabilityFor(PlanOperation operation, SnapshotItemKind kind) =>
        operation switch
        {
            PlanOperation.Create => $"SchemaMutation.{kind}.Create",
            PlanOperation.Update => $"SchemaMutation.{kind}.Update",
            PlanOperation.Delete => $"SchemaMutation.{kind}.Delete",
            _ => $"SchemaMutation.{kind}.NoOp",
        };

    private static bool DependsOn(DependencyGraph graph, string fromStableKey, string toStableKey)
    {
        if (string.IsNullOrWhiteSpace(fromStableKey) || string.IsNullOrWhiteSpace(toStableKey))
        {
            return false;
        }

        return graph.GetDependencies(fromStableKey)
            .Any(e => string.Equals(e.ToStableKey, toStableKey, StringComparison.Ordinal)
                      || e.ToStableKey.EndsWith(":" + ExtractGuidTail(toStableKey), StringComparison.OrdinalIgnoreCase));
    }

    private static string ItemKey(EnvironmentDifference difference) =>
        difference.State == DifferenceState.Removed
            ? difference.Target?.StableKey ?? difference.StableKey
            : difference.Source?.StableKey ?? difference.StableKey;

    private static string ExtractGuidTail(string stableKey)
    {
        int last = stableKey.LastIndexOf(':');
        return last >= 0 ? stableKey[(last + 1)..] : stableKey;
    }

    private static bool TryParseTrailingGuid(string stableKey, out Guid key)
    {
        key = default;
        int last = stableKey.LastIndexOf(':');
        string candidate = last >= 0 ? stableKey[(last + 1)..] : stableKey;
        return Guid.TryParse(candidate, out key);
    }

    private static PlanSummary BuildSummary(
        IReadOnlyList<PromotionStep> steps,
        IReadOnlyList<PlanWarning> warnings,
        IReadOnlyList<PlanBlocker> blockers,
        Dictionary<string, SelectionReason> selected)
    {
        ImpactRiskLevel overall = steps.Count == 0
            ? (blockers.Count > 0 ? ImpactRiskLevel.Critical : ImpactRiskLevel.Info)
            : steps.Max(s => s.RiskLevel);

        return new PlanSummary(
            steps.Count,
            steps.Count(s => s.Operation == PlanOperation.Create),
            steps.Count(s => s.Operation == PlanOperation.Update),
            steps.Count(s => s.Operation == PlanOperation.Delete),
            steps.Count(s => s.Destructive),
            steps.Count(s => s.RiskLevel == ImpactRiskLevel.Info),
            steps.Count(s => s.RiskLevel == ImpactRiskLevel.Low),
            steps.Count(s => s.RiskLevel == ImpactRiskLevel.Medium),
            steps.Count(s => s.RiskLevel == ImpactRiskLevel.High),
            steps.Count(s => s.RiskLevel == ImpactRiskLevel.Critical),
            warnings.Count,
            blockers.Count,
            selected.Count(s => s.Value is SelectionReason.UserSelected or SelectionReason.FullComparison),
            selected.Count(s => s.Value == SelectionReason.RequiredDependency),
            overall);
    }

    private static List<PlanBlocker> DeduplicateBlockers(List<PlanBlocker> blockers) =>
        blockers
            .GroupBy(b => $"{b.Code}|{b.RelatedItem}|{b.Message}", StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(b => b.Code, StringComparer.Ordinal)
            .ThenBy(b => b.RelatedItem, StringComparer.Ordinal)
            .ThenBy(b => b.Message, StringComparer.Ordinal)
            .ToList();

    private static List<PlanWarning> DeduplicateWarnings(List<PlanWarning> warnings) =>
        warnings
            .GroupBy(w => $"{w.Code}|{w.RelatedItem}|{w.Message}", StringComparer.Ordinal)
            .Select(g => g.First())
            .OrderBy(w => w.Code, StringComparer.Ordinal)
            .ThenBy(w => w.RelatedItem, StringComparer.Ordinal)
            .ThenBy(w => w.Message, StringComparer.Ordinal)
            .ToList();

    private static Guid CreateDeterministicId(string stableKey, PlanOperation operation, int sequence)
    {
        string material = $"{stableKey}|{(int)operation}|{sequence}|plan-step-v1";
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(material));
        return new Guid(hash.AsSpan(0, 16));
    }

    private sealed record DraftStep(
        string StableKey,
        PlanOperation Operation,
        EnvironmentDifference Difference,
        ImpactFinding? Finding,
        SelectionReason Reason,
        bool Destructive);
}
