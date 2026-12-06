import type { AiConnectionView } from "../../api/content-studio-ai-connections.api.js";
import type { GenerationWorkspaceOperation } from "../../api/content-studio-workspace.api.js";
import { CONTENT_STUDIO_NAV_ITEMS, CONTENT_STUDIO_SECTION_PATH } from "../../constants.js";

export const EMPTY_GUID = "00000000-0000-0000-0000-000000000000";

export const BRIEF_MAX = 4000;

export type AiWorkspaceStep = "select" | "operate" | "context" | "generate";

export type OperationOption = {
  value: GenerationWorkspaceOperation;
  term: string;
};

/** Same actionable operations as document AI Studio workspace view. */
export const OPERATION_OPTIONS: OperationOption[] = [
  { value: "improve-existing", term: "contentStudio_aiStudioOpImprove" },
  { value: "generate-new-text", term: "contentStudio_aiStudioOpGenerate" },
  { value: "rewrite-brand-voice", term: "contentStudio_aiStudioOpBrandVoice" },
  { value: "improve-seo-title", term: "contentStudio_aiStudioOpSeoTitle" },
  { value: "improve-seo-description", term: "contentStudio_aiStudioOpSeoDescription" },
  { value: "improve-headings", term: "contentStudio_aiStudioOpHeadings" },
  { value: "seo", term: "contentStudio_aiStudioOpSeo" },
  { value: "social", term: "contentStudio_aiStudioOpSocial" },
  { value: "health-remediate", term: "contentStudio_aiStudioOpHealth" },
];

export type RoadmapOperationOption = {
  value: string;
  term: string;
};

/** Roadmap-only operations — shown disabled; never submitted to APIs. */
export const ROADMAP_OPERATION_OPTIONS: RoadmapOperationOption[] = [
  { value: "block-grid", term: "contentStudio_aiWorkspaceOpBlockGrid" },
  { value: "image-generation", term: "contentStudio_aiWorkspaceOpImage" },
  { value: "translation", term: "contentStudio_aiWorkspaceOpTranslation" },
];

const ROADMAP_VALUES = new Set(ROADMAP_OPERATION_OPTIONS.map((o) => o.value));

export function isRoadmapOperation(value: string): boolean {
  return ROADMAP_VALUES.has(value);
}

export function filterConnectionsForSite(
  connections: readonly AiConnectionView[],
  siteRootKey: string,
  emptyGuid: string = EMPTY_GUID,
): AiConnectionView[] {
  return connections.filter(
    (c) =>
      c.enabled &&
      c.status === "Available" &&
      (c.siteScopeKey === emptyGuid || c.siteScopeKey === siteRootKey),
  );
}

const COARSE_IMPROVE_OPS = new Set([
  "improve",
  "improve-existing",
  "rewrite-brand-voice",
  "improve-seo-title",
  "improve-seo-description",
  "improve-headings",
  "simplify",
  "improve-readability",
  "adapt-audience",
]);

const COARSE_GENERATE_OPS = new Set(["generate", "generate-new-text", "generate-cta"]);

/**
 * Whether an operation may be selected in the workspace UI.
 * Roadmap items are never actionable. When the API omits supportedOperations, all mapped options stay enabled until readiness resolves.
 */
export function operationIsActionable(
  operation: string,
  supportedOperations: readonly string[] | undefined,
): boolean {
  if (isRoadmapOperation(operation)) return false;
  if (!supportedOperations?.length) return true;

  const normalized = new Set(supportedOperations.map((s) => s.trim().toLowerCase()));
  const op = operation.trim().toLowerCase();

  if (normalized.has(op)) return true;
  if (COARSE_GENERATE_OPS.has(op)) return normalized.has("generate") || normalized.has("generate-new-text");
  if (op === "seo" || op === "social" || op === "health-remediate") return normalized.has(op);
  if (COARSE_IMPROVE_OPS.has(op)) {
    return (
      normalized.has("improve") ||
      normalized.has("improve-existing") ||
      normalized.has("seo") ||
      normalized.has("social")
    );
  }
  return OPERATION_OPTIONS.some((o) => o.value === op);
}

export function businessBrandStudioHref(): string {
  const pathname =
    CONTENT_STUDIO_NAV_ITEMS.find((n) => n.pathname === "business-brand")?.pathname ?? "business-brand";
  return `${CONTENT_STUDIO_SECTION_PATH}/view/${pathname}`;
}

export function truncatePreview(value: string, max = 160): string {
  const text = value?.trim() || "—";
  return text.length > max ? `${text.slice(0, max - 1)}…` : text;
}

export type RecordedUsageView =
  | { kind: "recorded"; value: number }
  | { kind: "estimated"; value: number }
  | { kind: "unavailable" };

/** Prefer server-recorded usage; surface estimates only when explicitly flagged and no actual usage exists. */
export function formatRecordedUsage(job: {
  actualUsage?: number;
  estimatedUsage?: number;
  usageEstimated?: boolean;
}): RecordedUsageView {
  const actual = job.actualUsage ?? 0;
  if (Number.isFinite(actual) && actual > 0) {
    return { kind: "recorded", value: actual };
  }
  const estimated = job.estimatedUsage ?? 0;
  if (job.usageEstimated && Number.isFinite(estimated) && estimated > 0) {
    return { kind: "estimated", value: estimated };
  }
  return { kind: "unavailable" };
}

export function isValidProposalId(proposalId: string | null | undefined): boolean {
  const id = proposalId?.trim();
  return Boolean(id && id !== EMPTY_GUID);
}

/**
 * Match proposal or job culture to the Studio toolbar selection.
 * Empty proposal culture is treated as invariant and matches any resolved Studio culture.
 */
export function proposalMatchesStudioCulture(
  proposalCulture: string | null | undefined,
  selectedCulture: string | null | undefined,
): boolean {
  const selected = (selectedCulture ?? "").trim();
  const item = (proposalCulture ?? "").trim();
  if (!selected) return !item;
  if (!item) return true;
  return item.toLowerCase() === selected.toLowerCase();
}

export function resolveContentDisplayName(
  contentKey: string,
  names: ReadonlyMap<string, string> | Readonly<Record<string, string>>,
): string {
  if (!contentKey) return "—";
  if (names instanceof Map) {
    return names.get(contentKey)?.trim() || contentKey;
  }
  const record = names as Readonly<Record<string, string>>;
  const resolved = record[contentKey]?.trim();
  return resolved || contentKey;
}