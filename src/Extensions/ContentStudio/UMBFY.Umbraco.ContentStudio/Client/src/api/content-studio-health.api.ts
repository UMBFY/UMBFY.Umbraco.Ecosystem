import { CONTENT_STUDIO_HEALTH_PATH, CONTENT_STUDIO_HEALTH_SUMMARY_PATH } from "../constants.js";
import { contentStudioGet, type ContentStudioAuthConfig } from "./content-studio-http.js";

export type ContentAssessmentScope = "draft" | "published";

export type ContentHealthCategoryId =
  | "contentQuality"
  | "seoReadiness"
  | "accessibilityMedia"
  | "structureTrust";

export type ContentHealthSeverityId = "info" | "advisory" | "warning" | "critical";

export type ContentHealthStatusId =
  | "pass"
  | "fail"
  | "notApplicable"
  | "unknown"
  | "permissionRestricted"
  | "evaluationError";

export const CONTENT_HEALTH_CATEGORIES: readonly ContentHealthCategoryId[] = [
  "contentQuality",
  "seoReadiness",
  "accessibilityMedia",
  "structureTrust",
];

export const CONTENT_HEALTH_SEVERITIES: readonly ContentHealthSeverityId[] = [
  "critical",
  "warning",
  "advisory",
  "info",
];

export interface ContentHealthFinding {
  ruleId: string;
  ruleVersion: string;
  category: string;
  severity: string;
  status: string;
  title: string;
  explanation: string;
  remediation: string;
  propertyAlias?: string | null;
  /** The fields this is about, by the names editors see. */
  fieldNames?: string[];
  blockPath?: string | null;
  evidenceSummary?: string | null;
  scoreWeight?: number | null;
}

export interface ContentHealthCategoryScore {
  category: string;
  score: number | null;
  applicableRules: number;
  passedRules: number;
  failedRules: number;
  unknownRules: number;
  notApplicableRules: number;
  coverageRatio: number;
}

export interface ContentHealthAssessment {
  contentKey: string;
  contentName: string;
  documentTypeAlias: string;
  assessmentScope: string;
  culture?: string | null;
  scoringPolicyVersion: string;
  schemaFingerprint: string;
  assessedUtc: string;
  overallScore: number | null;
  contentQualityScore: number | null;
  seoReadinessScore: number | null;
  accessibilityMediaScore: number | null;
  structureTrustScore: number | null;
  coverageRatio: number;
  insufficientEvidence: boolean;
  findingCount: number;
  criticalFindingCount: number;
  warningFindingCount: number;
  priority: string;
  categoryScores: ContentHealthCategoryScore[];
  findings: ContentHealthFinding[];
}

export interface ContentHealthSummary {
  scoringPolicyVersion: string;
  assessmentScope: string;
  culture?: string | null;
  schemaFingerprint: string;
  assessedCount: number;
  scannedCount: number;
  truncated: boolean;
  pagesNeedingImprovement: number;
  highPriorityFindingCount: number;
  averageOverallScore: number | null;
  averageContentQualityScore: number | null;
  averageSeoReadinessScore: number | null;
  averageAccessibilityMediaScore: number | null;
  averageStructureTrustScore: number | null;
  averageCoverageRatio: number;
  insufficientEvidence: boolean;
  topFindings: ContentHealthFinding[];
  recommendedActions: string[];
  elapsedMilliseconds: number;
}

export interface ContentHealthAssessmentPage {
  items: ContentHealthAssessment[];
  total: number;
  skip: number;
  take: number;
  truncated: boolean;
  scanned: number;
  scoringPolicyVersion: string;
  assessmentScope: string;
}

export interface HealthQuery {
  skip?: number;
  take?: number;
  siteRootKey?: string;
  culture?: string;
  assessmentScope?: ContentAssessmentScope;
  category?: string;
  severity?: string;
  documentTypeAlias?: string;
  search?: string;
}

function withQuery(path: string, query: Record<string, string | number | undefined>): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === "") continue;
    params.set(key, String(value));
  }
  const qs = params.toString();
  return qs ? `${path}?${qs}` : path;
}

export async function fetchContentHealthSummary(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  query: Pick<HealthQuery, "siteRootKey" | "culture" | "assessmentScope" | "documentTypeAlias"> = {},
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentHealthSummary> {
  return contentStudioGet<ContentHealthSummary>(
    withQuery(CONTENT_STUDIO_HEALTH_SUMMARY_PATH, {
      siteRootKey: query.siteRootKey,
      culture: query.culture,
      assessmentScope: query.assessmentScope,
      documentTypeAlias: query.documentTypeAlias,
    }),
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchContentHealthPage(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  query: HealthQuery = {},
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentHealthAssessmentPage> {
  return contentStudioGet<ContentHealthAssessmentPage>(
    withQuery(CONTENT_STUDIO_HEALTH_PATH, {
      skip: query.skip,
      take: query.take,
      siteRootKey: query.siteRootKey,
      culture: query.culture,
      assessmentScope: query.assessmentScope,
      category: query.category,
      severity: query.severity,
      documentTypeAlias: query.documentTypeAlias,
      search: query.search,
    }),
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchContentHealthItem(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  key: string,
  query: Pick<HealthQuery, "culture" | "assessmentScope"> = {},
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentHealthAssessment> {
  return contentStudioGet<ContentHealthAssessment>(
    withQuery(`${CONTENT_STUDIO_HEALTH_PATH}/${encodeURIComponent(key)}`, {
      culture: query.culture,
      assessmentScope: query.assessmentScope,
    }),
    getConfig,
    signal,
    fetchImpl,
  );
}

/** Findings that failed (the actionable ones); other statuses are evidence-quality signals. */
export function failedFindings(findings: readonly ContentHealthFinding[]): ContentHealthFinding[] {
  const order = ["critical", "warning", "advisory", "info"];
  return findings
    .filter((f) => f.status === "fail")
    .sort((a, b) => order.indexOf(a.severity) - order.indexOf(b.severity));
}

/** Rounds a 0-100 score for display; `null` means insufficient evidence, never 0 or 100. */
export function formatScore(score: number | null | undefined): string | undefined {
  return score === null || score === undefined ? undefined : String(Math.round(score));
}

export function formatCoverage(ratio: number): string {
  return `${Math.round(ratio * 100)}%`;
}
