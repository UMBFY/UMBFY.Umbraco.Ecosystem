/**
 * Human-readable labels for licensing capability identifiers.
 *
 * These keys must match EnvironmentManagerCapabilities exactly. They previously did not: the map was
 * keyed on names the product never emits (SchemaCompare, EnvironmentBootstrap, DriftDetection…), so
 * every capability fell through to the leaf fallback and a licensed customer saw "Basic", "Create"
 * and four separate entries reading "Execute". The tests passed because they asserted the invented
 * keys rather than the real ones.
 */
const LABELS: Record<string, string> = {
  "EnvironmentManager.Dashboard": "Dashboard",
  "EnvironmentManager.ConnectionDiagnostics": "Connection diagnostics",
  "EnvironmentManager.Snapshots": "Schema snapshots",
  "EnvironmentManager.Compare": "Environment comparison",
  "EnvironmentManager.Drift.Basic": "Drift detection",
  "EnvironmentManager.MultiEnvironment": "Multiple environments",
  "Promotion.Plan.Create": "Promotion planning",
  "Promotion.Execute": "Promotion execution",
  "Bootstrap.Execute": "Environment bootstrap",
  "Verification.Execute": "Post-promotion verification",
  "Recovery.Execute": "Recovery",
  "Approval.Advanced": "Advanced approvals",
  "Cluster.Advanced": "Advanced cluster awareness",
  "Governance.Advanced": "Advanced governance",
  "Enterprise.IntegrationHooks": "Enterprise integration hooks",
};

export function humanizeCapability(id: string): string {
  if (!id) return "";
  if (LABELS[id]) return LABELS[id];
  // Fallback for an id added to the package before this map. Keeping the whole dotted id rather than
  // only its last segment means a new capability reads as unpolished rather than as a duplicate of an
  // existing row, which is what made the old output actively misleading.
  return id
    .replace(/\./g, " ")
    .replace(/([a-z])([A-Z])/g, "$1 $2")
    .replace(/[_-]+/g, " ")
    .replace(/\s+/g, " ")
    .trim();
}

export function humanizeCapabilities(ids: string[] | undefined | null): string[] {
  return (ids ?? []).map(humanizeCapability);
}
