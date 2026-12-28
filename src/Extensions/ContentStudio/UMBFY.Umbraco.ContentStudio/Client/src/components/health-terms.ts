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

interface HealthRule {
  /** The middle of the text keys: healthRule<term>Name, Problem, Why and Fix. */
  term: string;
  /** The task AI can do about it, when it can. */
  ai?: string;
}

/** The checks in plain language. The server's own texts are the fallback for a rule that is newer than this list. */
export const RULES: Record<string, HealthRule> = {
  "content.mandatory-filled": { term: "Mandatory" },
  "content.main-content-present": { term: "MainContent" },
  "content.thin-content-advisory": { term: "Thin" },
  "seo.title-present": { term: "SeoTitle", ai: "seo" },
  "seo.description-present": { term: "SeoDescription", ai: "seo" },
  "seo.title-length-advisory": { term: "SeoTitleLength", ai: "seo" },
  "seo.description-length-advisory": { term: "SeoDescriptionLength", ai: "seo" },
  "seo.duplicate-title-in-scope": { term: "SeoTitleDuplicate", ai: "seo" },
  "seo.canonical-url": { term: "Canonical" },
  "a11y.image-alt-text": { term: "AltText" },
  "a11y.link-labels": { term: "Links" },
  "structure.block-required-content": { term: "Blocks" },
};

export type RulePart = "Name" | "Problem" | "Why" | "Fix";

export const ruleTerm = (rule: HealthRule, part: RulePart): string => "contentStudio_" + `healthRule${rule.term}${part}`;

export const unknownRules = (ids: readonly string[]): string[] => ids.filter((id) => !(id in RULES));

/** The number a rule measured, such as "chars=72". */
export const ruleValues = (evidence: string | null | undefined): string[] => {
  const value = /^\w+=(\d+)$/.exec(evidence ?? "")?.[1];
  return value ? [value] : [];
};

export type ScoreLevel = "good" | "fair" | "poor" | "none";

export function scoreLevel(score: number | null | undefined): ScoreLevel {
  if (score === null || score === undefined) return "none";
  const shown = Math.round(score);
  return shown >= 80 ? "good" : shown >= 50 ? "fair" : "poor";
}

export const LEVEL_TERMS: Record<ScoreLevel, string> = {
  good: "contentStudio_healthLevelGood",
  fair: "contentStudio_healthLevelFair",
  poor: "contentStudio_healthLevelPoor",
  none: "contentStudio_healthNoScore",
};
