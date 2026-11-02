/** Human-readable labels for licensing capability identifiers. */
const LABELS: Record<string, string> = {
  SchemaCompare: "Schema comparison",
  SchemaComparison: "Schema comparison",
  SchemaDeploy: "Schema deployment",
  SchemaDeployment: "Schema deployment",
  EnvironmentBootstrap: "Environment bootstrap",
  Bootstrap: "Environment bootstrap",
  Verification: "Verification",
  PostPromotionVerification: "Verification",
  Recovery: "Recovery",
  AdvancedApprovals: "Advanced approvals",
  Approvals: "Approvals",
  DriftDetection: "Drift detection",
  ImpactAnalysis: "Impact analysis",
  DependencyGraph: "Dependency graph",
  PromotionPlanning: "Promotion planning",
  ControlledPromotion: "Controlled promotion",
};

export function humanizeCapability(id: string): string {
  if (!id) return "";
  if (LABELS[id]) return LABELS[id];
  // Fallback: split PascalCase / dotted ids without exposing raw dumps as primary UX.
  const leaf = id.includes(".") ? id.split(".").pop()! : id;
  return leaf
    .replace(/([a-z])([A-Z])/g, "$1 $2")
    .replace(/[_-]+/g, " ")
    .replace(/\s+/g, " ")
    .trim();
}

export function humanizeCapabilities(ids: string[] | undefined | null): string[] {
  return (ids ?? []).map(humanizeCapability);
}
