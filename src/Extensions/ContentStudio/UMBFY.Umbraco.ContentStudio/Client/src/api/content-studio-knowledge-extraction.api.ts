import { CONTENT_STUDIO_BUSINESS_PROFILES_PATH } from "../constants.js";
import {
  contentStudioGet,
  contentStudioSendJson,
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "./content-studio-http.js";
import type { KnowledgeSourceView } from "./content-studio-business-profiles.api.js";

export type {
  ContentStudioAuthConfig,
  ContentStudioRequestErrorKind as ContentStudioKnowledgeExtractionErrorKind,
};
export { ContentStudioRequestError, requestErrorKind as knowledgeExtractionErrorKind };

export type KnowledgeSourceStatus =
  | "Registered"
  | "Extracting"
  | "Extracted"
  | "Stale"
  | "PartiallyExtracted"
  | "Inaccessible"
  | "Missing"
  | "Failed"
  | "Invalidated"
  | string;

export type KnowledgeExtractionJobState =
  | "Queued"
  | "Running"
  | "Completed"
  | "Failed"
  | "Cancelled"
  | string;

export interface KnowledgeDiscoverRequest {
  siteRootKey: string;
  culture?: string | null;
  contentKeys?: string[] | null;
  includeDescendants?: boolean;
  maxDescendants?: number | null;
}

export interface KnowledgeEligibleContentView {
  contentKey: string;
  name: string;
  contentTypeKey: string;
  contentTypeAlias: string;
  siteRootKey: string;
  culture?: string | null;
  alreadyRegistered: boolean;
  existingSourceId?: string | null;
}

export interface KnowledgeDiscoverResponse {
  candidates: KnowledgeEligibleContentView[];
  truncatedAt: number;
  truncated: boolean;
}

export interface KnowledgeExtractionPreflightRequest {
  siteRootKey: string;
  culture?: string | null;
  contentKeys?: string[] | null;
  includeDescendants?: boolean;
  maxDescendants?: number | null;
  sourceIds?: string[] | null;
}

export interface KnowledgeExtractionPreflightResult {
  canExtract: boolean;
  eligibleSources: number;
  eligibleContentNodes: number;
  estimatedMaxItems: number;
  blockingReasons: string[];
  warnings: string[];
}

export interface KnowledgeExtractionStartRequest {
  siteRootKey: string;
  culture?: string | null;
  contentKeys?: string[] | null;
  includeDescendants?: boolean;
  maxDescendants?: number | null;
  sourceIds?: string[] | null;
  idempotencyKey?: string | null;
}

export interface KnowledgeExtractionProgress {
  discovered: number;
  extracted: number;
  skipped: number;
  failed: number;
  truncated: number;
  sourcesCompleted: number;
  sourcesFailed: number;
}

export interface KnowledgeExtractionJobView {
  id: string;
  profileId: string;
  state: KnowledgeExtractionJobState;
  revision: number;
  siteRootKey: string;
  culture: string;
  progress: KnowledgeExtractionProgress;
  failureMessage?: string | null;
  attemptCount: number;
  createdUtc: string;
  updatedUtc: string;
  completedUtc?: string | null;
  cancelRequested?: boolean;
}

export interface KnowledgeInventoryQuery {
  skip?: number;
  take?: number;
  sourceId?: string | null;
  status?: string | null;
  q?: string | null;
  /** Optional Studio website scope (applied before pagination). */
  siteRootKey?: string | null;
  /** Optional Studio culture scope; empty string + cultureScoped = invariant-only. */
  culture?: string | null;
  /** When true, apply culture filter (including empty = invariant/shared-only). */
  cultureScoped?: boolean | null;
}

export interface KnowledgeItemView {
  id: string;
  profileId: string;
  sourceId: string;
  siteRootKey: string;
  contentKey?: string | null;
  contentTypeKey: string;
  propertyAlias: string;
  blockElementKey?: string | null;
  culture: string;
  semanticRole?: string | null;
  knowledgeCategory?: string | null;
  extractedText: string;
  sourceRevision: string;
  extractedUtc: string;
  contentFingerprint: string;
  extractionStatus: string;
  revision: number;
  contentAccessible?: boolean;
}

export interface KnowledgeInventoryPage {
  items: KnowledgeItemView[];
  total: number;
  skip: number;
  take: number;
}

export interface KnowledgeSourceDetailView {
  source: KnowledgeSourceView;
  itemCount: number;
  sampleItems: KnowledgeItemView[];
  isStale?: boolean;
  currentContentRevision?: string | null;
}

export interface KnowledgeDeleteItemsRequest {
  expectedSourceRevision?: number | null;
  deleteSource?: boolean;
}

export interface KnowledgeExtractionCoverageSummary {
  total: number;
  registered: number;
  extracting: number;
  extracted: number;
  stale: number;
  partiallyExtracted: number;
  inaccessible: number;
  missing: number;
  failed: number;
  other: number;
  itemCount: number;
}

type GetConfig = () => Promise<ContentStudioAuthConfig>;

function profilesPath(suffix = ""): string {
  return `${CONTENT_STUDIO_BUSINESS_PROFILES_PATH}${suffix}`;
}

function appendQuery(path: string, params: Record<string, string | number | undefined | null>): string {
  const query = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === undefined || value === null || value === "") continue;
    query.set(key, String(value));
  }
  const qs = query.toString();
  return qs ? `${path}?${qs}` : path;
}

export function isTerminalKnowledgeJobState(state: string): boolean {
  return state === "Completed" || state === "Failed" || state === "Cancelled";
}

export function isActiveKnowledgeJobState(state: string): boolean {
  return state === "Queued" || state === "Running";
}

/** Localization key suffix for a knowledge source status (contentStudio_biKnowledgeStatus*). */
export function knowledgeSourceStatusTermKey(status: string): string {
  switch (status) {
    case "Registered":
      return "biKnowledgeStatusRegistered";
    case "Extracting":
      return "biKnowledgeStatusExtracting";
    case "Extracted":
      return "biKnowledgeStatusExtracted";
    case "Stale":
      return "biKnowledgeStatusStale";
    case "PartiallyExtracted":
      return "biKnowledgeStatusPartiallyExtracted";
    case "Inaccessible":
      return "biKnowledgeStatusInaccessible";
    case "Missing":
      return "biKnowledgeStatusMissing";
    case "Failed":
      return "biKnowledgeStatusFailed";
    case "Invalidated":
      return "biKnowledgeStatusInvalidated";
    default:
      return "biKnowledgeStatusUnknown";
  }
}

export function summarizeKnowledgeCoverage(
  sources: Array<Pick<KnowledgeSourceView, "status" | "itemCount">>,
): KnowledgeExtractionCoverageSummary {
  const summary: KnowledgeExtractionCoverageSummary = {
    total: sources.length,
    registered: 0,
    extracting: 0,
    extracted: 0,
    stale: 0,
    partiallyExtracted: 0,
    inaccessible: 0,
    missing: 0,
    failed: 0,
    other: 0,
    itemCount: 0,
  };

  for (const source of sources) {
    summary.itemCount += source.itemCount ?? 0;
    switch (source.status) {
      case "Registered":
        summary.registered += 1;
        break;
      case "Extracting":
        summary.extracting += 1;
        break;
      case "Extracted":
        summary.extracted += 1;
        break;
      case "Stale":
        summary.stale += 1;
        break;
      case "PartiallyExtracted":
        summary.partiallyExtracted += 1;
        break;
      case "Inaccessible":
        summary.inaccessible += 1;
        break;
      case "Missing":
        summary.missing += 1;
        break;
      case "Failed":
        summary.failed += 1;
        break;
      default:
        summary.other += 1;
        break;
    }
  }

  return summary;
}

export function buildKnowledgeInventoryQuery(query: KnowledgeInventoryQuery = {}): string {
  return appendQuery("", {
    skip: query.skip ?? 0,
    take: query.take ?? 25,
    sourceId: query.sourceId,
    status: query.status,
    q: query.q,
    siteRootKey: query.siteRootKey,
    // Empty culture is omitted; cultureScoped=true alone means explicit invariant/shared-only.
    culture: query.culture?.trim() || null,
    cultureScoped: query.cultureScoped == null ? null : query.cultureScoped ? "true" : "false",
  });
}

export function discoverKnowledgeSources(
  profileId: string,
  request: KnowledgeDiscoverRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeDiscoverResponse> {
  return contentStudioSendJson(
    profilesPath(`/${profileId}/knowledge-sources/discover`),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<KnowledgeDiscoverResponse>;
}

export function preflightKnowledgeExtraction(
  profileId: string,
  request: KnowledgeExtractionPreflightRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeExtractionPreflightResult> {
  return contentStudioSendJson(
    profilesPath(`/${profileId}/knowledge-sources/extraction/preflight`),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<KnowledgeExtractionPreflightResult>;
}

export function startKnowledgeExtractionJob(
  profileId: string,
  request: KnowledgeExtractionStartRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeExtractionJobView> {
  return contentStudioSendJson(
    profilesPath(`/${profileId}/knowledge-sources/extraction/jobs`),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<KnowledgeExtractionJobView>;
}

export function fetchKnowledgeExtractionJob(
  profileId: string,
  jobId: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeExtractionJobView> {
  return contentStudioGet(
    profilesPath(`/${profileId}/knowledge-sources/extraction/jobs/${jobId}`),
    getConfig,
    signal,
    fetchImpl,
  );
}

export function cancelKnowledgeExtractionJob(
  profileId: string,
  jobId: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeExtractionJobView> {
  return contentStudioSendJson(
    profilesPath(`/${profileId}/knowledge-sources/extraction/jobs/${jobId}/cancel`),
    "POST",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  ) as Promise<KnowledgeExtractionJobView>;
}

export function fetchKnowledgeInventory(
  profileId: string,
  query: KnowledgeInventoryQuery = {},
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeInventoryPage> {
  const qs = buildKnowledgeInventoryQuery(query);
  return contentStudioGet(profilesPath(`/${profileId}/knowledge-inventory${qs}`), getConfig, signal, fetchImpl);
}

export function fetchKnowledgeSourceDetail(
  sourceId: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeSourceDetailView> {
  return contentStudioGet(profilesPath(`/knowledge-sources/${sourceId}/detail`), getConfig, signal, fetchImpl);
}

export function reextractKnowledgeSource(
  sourceId: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<KnowledgeExtractionJobView> {
  return contentStudioSendJson(
    profilesPath(`/knowledge-sources/${sourceId}/reextract`),
    "POST",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  ) as Promise<KnowledgeExtractionJobView>;
}

export function deleteKnowledgeItems(
  sourceId: string,
  request: KnowledgeDeleteItemsRequest = {},
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<void> {
  const path = appendQuery(profilesPath(`/knowledge-sources/${sourceId}/items`), {
    expectedSourceRevision: request.expectedSourceRevision,
    deleteSource: request.deleteSource ? "true" : undefined,
  });
  return contentStudioSendJson(path, "DELETE", getConfig, undefined, signal, fetchImpl).then(() => undefined);
}

export interface KnowledgeJobPollingOptions {
  initialDelayMs?: number;
  maxDelayMs?: number;
  maxAttempts?: number;
  signal?: AbortSignal;
  onUpdate?: (job: KnowledgeExtractionJobView) => void;
}

/**
 * Bounded exponential backoff polling for a knowledge extraction job.
 * Stops on terminal state, abort, or attempt budget. Never invents a percentage.
 */
export async function pollKnowledgeExtractionJobUntilTerminal(
  profileId: string,
  jobId: string,
  getConfig: GetConfig,
  options: KnowledgeJobPollingOptions = {},
  fetchImpl: typeof fetch = fetch,
): Promise<KnowledgeExtractionJobView> {
  const initialDelayMs = options.initialDelayMs ?? 1000;
  const maxDelayMs = options.maxDelayMs ?? 8000;
  const maxAttempts = options.maxAttempts ?? 60;
  let delay = initialDelayMs;
  let last: KnowledgeExtractionJobView | undefined;

  for (let attempt = 0; attempt < maxAttempts; attempt++) {
    if (options.signal?.aborted) {
      throw new DOMException("Aborted", "AbortError");
    }

    last = await fetchKnowledgeExtractionJob(profileId, jobId, getConfig, options.signal, fetchImpl);
    options.onUpdate?.(last);
    if (isTerminalKnowledgeJobState(last.state)) {
      return last;
    }

    await sleep(delay, options.signal);
    delay = Math.min(maxDelayMs, Math.round(delay * 1.5));
  }

  if (!last) {
    throw new Error("Knowledge extraction job polling produced no result.");
  }
  return last;
}

function sleep(ms: number, signal?: AbortSignal): Promise<void> {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) {
      reject(new DOMException("Aborted", "AbortError"));
      return;
    }
    const timer = setTimeout(() => {
      signal?.removeEventListener("abort", onAbort);
      resolve();
    }, ms);
    const onAbort = () => {
      clearTimeout(timer);
      reject(new DOMException("Aborted", "AbortError"));
    };
    signal?.addEventListener("abort", onAbort, { once: true });
  });
}
