/** Localization terms for server-provided health identifiers. Unknown ids fall back to the raw value. */

export const CATEGORY_TERMS: Record<string, string> = {
  contentQuality: "contentStudio_categoryContentQuality",
  seoReadiness: "contentStudio_categorySeoReadiness",
  accessibilityMedia: "contentStudio_categoryAccessibilityMedia",
  structureTrust: "contentStudio_categoryStructureTrust",
};

export const SEVERITY_TERMS: Record<string, string> = {
  critical: "contentStudio_severityCritical",
  warning: "contentStudio_severityWarning",
  advisory: "contentStudio_severityAdvisory",
  info: "contentStudio_severityInfo",
};

export const PRIORITY_TERMS: Record<string, string> = {
  high: "contentStudio_priorityHigh",
  medium: "contentStudio_priorityMedium",
  low: "contentStudio_priorityLow",
};

export const STATUS_TERMS: Record<string, string> = {
  unknown: "contentStudio_statusUnknown",
  permissionRestricted: "contentStudio_statusPermissionRestricted",
  evaluationError: "contentStudio_statusEvaluationError",
};

export function severityColor(severity: string): "danger" | "warning" | "default" {
  if (severity === "critical") return "danger";
  if (severity === "warning") return "warning";
  return "default";
}

export function priorityColor(priority: string): "danger" | "warning" | "positive" {
  if (priority === "high") return "danger";
  if (priority === "medium") return "warning";
  return "positive";
}
