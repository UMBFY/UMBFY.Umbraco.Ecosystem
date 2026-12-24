import {
  CONTENT_STUDIO_MAPPINGS_AI_PATH,
  CONTENT_STUDIO_MAPPINGS_EFFECTIVE_PATH,
  CONTENT_STUDIO_MAPPINGS_EXPORT_PATH,
  CONTENT_STUDIO_MAPPINGS_IMPORT_APPLY_PATH,
  CONTENT_STUDIO_MAPPINGS_IMPORT_PREVIEW_PATH,
  CONTENT_STUDIO_MAPPINGS_PATH,
  CONTENT_STUDIO_MAPPINGS_PROMOTE_BULK_PATH,
  CONTENT_STUDIO_MAPPINGS_PROMOTE_PATH,
  CONTENT_STUDIO_MAPPINGS_SUGGESTIONS_PATH,
} from "../constants.js";
import {
  contentStudioGet,
  contentStudioSendJson,
  type ContentStudioAuthConfig,
} from "./content-studio-http.js";

export type SemanticMappingDisposition = "Property" | "None";
export type SemanticMappingConfidence =
  | "explicit"
  | "explicitNone"
  | "suggested"
  | "unmapped"
  | "ambiguous";

export type SemanticSuggestionStrength = "strong" | "moderate" | "weak" | "ambiguous" | string;

export interface SemanticMappingView {
  id: string;
  siteRootKey: string;
  scopeKind: string;
  contentTypeKey: string;
  contentTypeAlias: string;
  culture: string;
  role: string;
  disposition: string;
  propertyTypeKey?: string | null;
  propertyAlias?: string | null;
  source: string;
  bindingFingerprint: string;
  status: string;
  revision: number;
  confidence: SemanticMappingConfidence | string;
  reason?: string | null;
  isWriteEligible: boolean;
  /** The mapping is stored on a composition of this type. */
  isInherited?: boolean;
}

export interface SemanticEffectiveMappingsResponse {
  siteRootKey: string;
  contentTypeKey: string;
  contentTypeAlias: string;
  culture?: string | null;
  mappings: SemanticMappingView[];
  driftCount: number;
}

export interface SemanticSuggestionAlternativeView {
  propertyAlias: string;
  propertyName?: string | null;
  strength: SemanticSuggestionStrength;
  reason: string;
  propertyEditorAlias?: string | null;
  editorKind?: string | null;
  generationWriteCompatible?: boolean;
}

export interface SemanticSuggestionView {
  role: string;
  propertyAlias: string;
  reason: string;
  /** Legacy field: mirrors strength category (never a percentage). */
  confidence: string;
  strength?: SemanticSuggestionStrength;
  propertyName?: string | null;
  propertyEditorAlias?: string | null;
  editorKind?: string | null;
  generationWriteCompatible?: boolean;
  alternatives?: SemanticSuggestionAlternativeView[];
  alreadyDecided?: boolean;
}

export interface SemanticMappingWriteRequest {
  siteRootKey: string;
  scopeKind: string;
  contentTypeKey: string;
  contentTypeAlias?: string | null;
  culture?: string | null;
  role: string;
  disposition: SemanticMappingDisposition | string;
  propertyTypeKey?: string | null;
  propertyAlias?: string | null;
  expectedRevision?: number | null;
}

export interface SemanticBulkPromoteRequest {
  /** Guards stale bulk payloads after document-type switch. */
  expectedContentTypeKey?: string | null;
  items: SemanticMappingWriteRequest[];
}

export interface SemanticBulkPromoteSkip {
  role: string;
  reason: string;
}

export interface SemanticBulkPromoteFailure {
  role: string;
  message: string;
}

export interface SemanticBulkPromoteResult {
  created: SemanticMappingView[];
  skipped: SemanticBulkPromoteSkip[];
  failures: SemanticBulkPromoteFailure[];
}

export interface SemanticMappingExportDocument {
  schemaVersion: string;
  exportedUtc: string;
  mappings: Array<Record<string, unknown>>;
  guidance: Array<Record<string, unknown>>;
}

export interface SemanticImportPreviewResult {
  acceptedCount: number;
  rejectedCount: number;
  issues: string[];
  acceptedMappings: Array<Record<string, unknown>>;
  acceptedGuidance: Array<Record<string, unknown>>;
}

export interface SemanticImportApplyResult {
  createdMappings: number;
  createdGuidance: number;
  issues: string[];
}

export type FetchMappingSuggestionsOptions = {
  siteRootKey?: string;
  culture?: string;
  includeAlreadyDecided?: boolean;
};

function withQuery(path: string, params: Record<string, string | number | boolean | undefined | null>): string {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null || value === "") continue;
    query.set(key, String(value));
  }
  const qs = query.toString();
  return qs ? `${path}?${qs}` : path;
}

export async function fetchEffectiveMappings(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  contentTypeKey: string,
  siteRootKey?: string,
  culture?: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticEffectiveMappingsResponse> {
  const path = withQuery(CONTENT_STUDIO_MAPPINGS_EFFECTIVE_PATH, {
    contentTypeKey,
    siteRootKey,
    culture,
  });
  return contentStudioGet(path, getConfig, signal, fetchImpl);
}

export async function fetchMappingSuggestions(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  contentTypeKey: string,
  options?: FetchMappingSuggestionsOptions,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticSuggestionView[]> {
  const path = withQuery(CONTENT_STUDIO_MAPPINGS_SUGGESTIONS_PATH, {
    contentTypeKey,
    siteRootKey: options?.siteRootKey,
    culture: options?.culture,
    includeAlreadyDecided:
      options?.includeAlreadyDecided === undefined ? undefined : options.includeAlreadyDecided,
  });
  return contentStudioGet(path, getConfig, signal, fetchImpl);
}

export async function createMapping(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  request: SemanticMappingWriteRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticMappingView> {
  const created = await contentStudioSendJson<SemanticMappingView>(
    CONTENT_STUDIO_MAPPINGS_PATH,
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  );
  if (!created) throw new Error("Create mapping returned an empty body.");
  return created;
}

export async function updateMapping(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  request: SemanticMappingWriteRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticMappingView> {
  const updated = await contentStudioSendJson<SemanticMappingView>(
    `${CONTENT_STUDIO_MAPPINGS_PATH}/${id}`,
    "PUT",
    getConfig,
    request,
    signal,
    fetchImpl,
  );
  if (!updated) throw new Error("Update mapping returned an empty body.");
  return updated;
}

export async function deleteMapping(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<void> {
  const path = withQuery(`${CONTENT_STUDIO_MAPPINGS_PATH}/${id}`, { expectedRevision });
  await contentStudioSendJson(path, "DELETE", getConfig, undefined, signal, fetchImpl);
}

export async function promoteSuggestion(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  request: SemanticMappingWriteRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticMappingView> {
  const created = await contentStudioSendJson<SemanticMappingView>(
    CONTENT_STUDIO_MAPPINGS_PROMOTE_PATH,
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  );
  if (!created) throw new Error("Promote suggestion returned an empty body.");
  return created;
}

export async function promoteSuggestionsBulk(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  request: SemanticBulkPromoteRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticBulkPromoteResult> {
  const result = await contentStudioSendJson<SemanticBulkPromoteResult>(
    CONTENT_STUDIO_MAPPINGS_PROMOTE_BULK_PATH,
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Bulk promote returned an empty body.");
  return result;
}

export async function reconfirmMapping(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticMappingView> {
  const path = withQuery(`${CONTENT_STUDIO_MAPPINGS_PATH}/${id}/reconfirm`, { expectedRevision });
  const updated = await contentStudioSendJson<SemanticMappingView>(
    path,
    "POST",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  );
  if (!updated) throw new Error("Reconfirm mapping returned an empty body.");
  return updated;
}

export async function exportMappings(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  siteRootKey?: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticMappingExportDocument> {
  const path = withQuery(CONTENT_STUDIO_MAPPINGS_EXPORT_PATH, { siteRootKey });
  return contentStudioGet(path, getConfig, signal, fetchImpl);
}

export async function previewImportMappings(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  document: SemanticMappingExportDocument,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticImportPreviewResult> {
  const preview = await contentStudioSendJson<SemanticImportPreviewResult>(
    CONTENT_STUDIO_MAPPINGS_IMPORT_PREVIEW_PATH,
    "POST",
    getConfig,
    document,
    signal,
    fetchImpl,
  );
  if (!preview) throw new Error("Import preview returned an empty body.");
  return preview;
}

export async function applyImportMappings(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  document: SemanticMappingExportDocument,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<SemanticImportApplyResult> {
  const result = await contentStudioSendJson<SemanticImportApplyResult>(
    CONTENT_STUDIO_MAPPINGS_IMPORT_APPLY_PATH,
    "POST",
    getConfig,
    document,
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Import apply returned an empty body.");
  return result;
}

/** Eligible for bulk approve: not already decided, unambiguous, generation-write-compatible. */
export function isBulkPromotableSuggestion(suggestion: SemanticSuggestionView): boolean {
  if (suggestion.alreadyDecided) return false;
  if (!suggestion.propertyAlias?.trim()) return false;
  if (suggestion.generationWriteCompatible === false) return false;
  const strength = (suggestion.strength ?? suggestion.confidence ?? "").toLowerCase();
  if (strength === "ambiguous") return false;
  return true;
}

/** Who decided what a field is used for: `none` is a person's choice not to use any field. */
export type MappingSetBy = "you" | "ai" | "none" | "automatic" | "shared" | "open";

export function mappingSetBy(mapping: SemanticMappingView): MappingSetBy {
  switch ((mapping.confidence ?? "").toLowerCase()) {
    case "explicit":
      return mapping.source === "Ai" ? "ai" : "you";
    case "explicitnone":
      return "none";
    case "automatic":
      return "automatic";
    case "compositioninherited":
      return "shared";
    default:
      return "open";
  }
}

/**
 * True when the mapping is stored on this type. A mapping that comes from a composition carries that composition's id,
 * so changing it here must create a new one: updating it would take it away from every other type.
 */
export function isOwnMapping(mapping: SemanticMappingView): boolean {
  return mapping.revision > 0 && !mapping.isInherited;
}

/** A suggestion only needs a person when nothing is in use for the role and nobody has decided. */
export function needsChoice(suggestion: SemanticSuggestionView, mappings: readonly SemanticMappingView[]): boolean {
  if (suggestion.alreadyDecided) return false;
  const mapping = mappings.find((m) => m.role === suggestion.role);
  return !mapping || mappingSetBy(mapping) === "open";
}

/** The field changed after somebody chose it, or two compositions disagree: AI does not write to it until it is checked. */
export function needsCheck(mapping: SemanticMappingView): boolean {
  return ["NeedsReview", "Broken", "Ambiguous"].includes(mapping.status);
}

export interface AiMappingStatus {
  /** Page types with a role that nobody decided and a field that could fit it. */
  openTypes: number;
  connectionName?: string | null;
  connectionHost?: string | null;
  /** Why AI cannot be used now. */
  reason?: string | null;
  runningJobId?: string | null;
  /** AI looked at these types before, and nothing has changed since. */
  alreadyAsked: boolean;
}

export interface AiMappingRun {
  jobId: string;
  state: string;
  message?: string | null;
  types: { contentTypeKey: string; contentTypeName: string; chosen: { role: string; propertyAlias: string; propertyName: string }[] }[];
  /** Some page types were not reached; asking again continues with them. */
  incomplete: boolean;
}

/** Leave out the type to ask about every page type. */
export function fetchAiMappingStatus(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  contentTypeKey?: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiMappingStatus> {
  const query = contentTypeKey ? `?contentTypeKey=${encodeURIComponent(contentTypeKey)}` : "";
  return contentStudioGet<AiMappingStatus>(`${CONTENT_STUDIO_MAPPINGS_AI_PATH}${query}`, getConfig, signal, fetchImpl);
}

export async function startAiMapping(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  contentTypeKey: string | undefined,
  requestId: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiMappingRun> {
  const run = await contentStudioSendJson<AiMappingRun>(
    CONTENT_STUDIO_MAPPINGS_AI_PATH,
    "POST",
    getConfig,
    { contentTypeKey: contentTypeKey ?? null, requestId },
    signal,
    fetchImpl,
  );
  if (!run) throw new Error("Start AI mapping returned an empty body.");
  return run;
}

export function fetchAiMappingRun(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  jobId: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiMappingRun> {
  return contentStudioGet<AiMappingRun>(
    `${CONTENT_STUDIO_MAPPINGS_AI_PATH}/${encodeURIComponent(jobId)}`,
    getConfig,
    signal,
    fetchImpl,
  );
}
