using System.Text;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Dependencies;

/// <summary>Deterministic fingerprint for a dependency graph (no timestamps).</summary>
public static class DependencyGraphFingerprint
{
    public static string Compute(
        string graphSchemaVersion,
        string snapshotFingerprint,
        IEnumerable<DependencyNode> nodes,
        IEnumerable<DependencyEdge> edges)
    {
        IOrderedEnumerable<DependencyNode> orderedNodes = nodes
            .OrderBy(n => (int)n.Kind)
            .ThenBy(n => n.StableKey, StringComparer.Ordinal);

        IOrderedEnumerable<DependencyEdge> orderedEdges = edges
            .OrderBy(e => e.FromStableKey, StringComparer.Ordinal)
            .ThenBy(e => e.ToStableKey, StringComparer.Ordinal)
            .ThenBy(e => (int)e.Type)
            .ThenBy(e => e.EvidencePath, StringComparer.Ordinal);

        var builder = new StringBuilder();
        builder.Append(graphSchemaVersion);
        builder.Append('\n');
        builder.Append(snapshotFingerprint);
        builder.Append('\n');
        builder.Append("nodes\n");
        foreach (DependencyNode node in orderedNodes)
        {
            builder.Append((int)node.Kind);
            builder.Append('|');
            builder.Append(node.StableKey);
            builder.Append('|');
            builder.Append(node.LogicalIdentity ?? string.Empty);
            builder.Append('|');
            builder.Append(node.Fingerprint);
            builder.Append('\n');
        }

        builder.Append("edges\n");
        foreach (DependencyEdge edge in orderedEdges)
        {
            builder.Append(edge.FromStableKey);
            builder.Append('|');
            builder.Append(edge.ToStableKey);
            builder.Append('|');
            builder.Append((int)edge.Type);
            builder.Append('|');
            builder.Append((int)edge.Requirement);
            builder.Append('|');
            builder.Append((int)edge.Resolution);
            builder.Append('|');
            builder.Append((int)edge.Confidence);
            builder.Append('|');
            builder.Append(edge.EvidencePath);
            builder.Append('\n');
        }

        return SnapshotFingerprint.Sha256Hex(builder.ToString());
    }
}
