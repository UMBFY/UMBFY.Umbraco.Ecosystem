import { CONTENT_STUDIO_BUSINESS_PROFILES_PATH } from "../constants.js";
import {
  contentStudioGet,
  contentStudioSendJson,
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "./content-studio-http.js";
import {
  createJobIdempotencyKey,
  isCancellableJobState,
  isTerminalJobState,
  type GenerationJobView,
} from "./content-studio-jobs.api.js";

export type {
  ContentStudioAuthConfig,
  ContentStudioRequestErrorKind as ContentStudioBusinessDiscoveryErrorKind,
};
export { ContentStudioRequestError, requestErrorKind as businessDiscoveryErrorKind };
export { createJobIdempotencyKey as createBusinessDiscoveryIdempotencyKey };
export { isCancellableJobState as isCancellableDiscoveryJobState, isTerminalJobState as isTerminalDiscoveryJobState };
export type { GenerationJobView as BusinessDiscoveryJobView };

export interface BusinessDiscoveryPreflightRequest {
  profileId: string;
  siteRootKey: string;
  culture?: string | null;
  sourceIds?: string[] | null;
  manualSourceIds?: string[] | null;
  scopes?: string[] | null;
  providerConnectionId: string;
  includeCurrentDocuments?: boolean;
}

export interface BusinessDiscoveryExcludedSource {
  id: string;
  reason: string;
}

export interface BusinessDiscoveryPreflightResult {
  canStart: boolean;
  blockers: string[];
  warnings: string[];
  selectedSourceCount: number;
  estimatedContextChars: number;
  estimatedTokens: number;
  includedCategories: string[];
  excludedSources: BusinessDiscoveryExcludedSource[];
  destinationHost?: string | null;
  requiresConsent: boolean;
  consentPolicyVersion?: string | null;
  consentCategoriesRequired: string[];
  applyTarget: "global" | "culture";
  applyTargetCulture?: string | null;
}

export interface BusinessDiscoveryStartRequest extends BusinessDiscoveryPreflightRequest {
  idempotencyKey?: string | null;
  expectedProfileRevision: number;
  consentAcknowledged?: boolean;
}

export interface BusinessDiscoverySuggestionView {
  id: string;
  fieldPath: string;
  documentKind: string;
  operationType: string;
  currentValue?: string | null;
  proposedValue?: string | null;
  sourceIds: string[];
  itemIds: string[];
  evidenceClass: string;
  reason: string;
  validationStatus: string;
  reviewStatus: string;
  revision: number;
}

export interface BusinessDiscoveryProposalSummaryView {
  id: string;
  jobId: string;
  state: string;
  revision: number;
  siteRootKey: string;
  culture: string;
  createdUtc: string;
  expiresUtc: string;
  itemCount: number;
}

export interface BusinessDiscoveryProposalView {
  id: string;
  jobId: string;
  profileId: string;
  state: string;
  revision: number;
  siteRootKey: string;
  culture: string;
  applyTarget: "global" | "culture";
  applyTargetCulture?: string | null;
  scopes: string[];
  suggestions: BusinessDiscoverySuggestionView[];
  createdUtc: string;
  expiresUtc: string;
  canDecide: boolean;
}

export interface BusinessDiscoveryProposalListView {
  items: BusinessDiscoveryProposalSummaryView[];
  total: number;
  skip: number;
  take: number;
}

export interface BusinessDiscoveryItemDecision {
  itemId: string;
  decision?: string | null;
  editedValue?: string | null;
}

export interface BusinessDiscoveryDecisionRequest {
  expectedRevision: number;
  decisions?: BusinessDiscoveryItemDecision[] | null;
}

export interface BusinessDiscoveryApplyRequest {
  expectedRevision: number;
  expectedProfileRevision: number;
  expectedCultureOverrideRevision?: number | null;
  idempotencyKey?: string | null;
}

export interface BusinessDiscoveryProposalQuery {
  state?: string | null;
  /** Optional website filter applied before pagination. */
  siteRootKey?: string | null;
  /** Selected culture; empty string is omitted — use cultureScoped alone for invariant-only. */
  culture?: string | null;
  /** When true, apply culture before pagination (cultureScoped alone ⇒ invariant/blank-only). */
  cultureScoped?: boolean | null;
  skip?: number;
  take?: number;
}

type GetConfig = () => Promise<ContentStudioAuthConfig>;

function profilesPath(suffix = ""): string {
  return `${CONTENT_STUDIO_BUSINESS_PROFILES_PATH}${suffix}`;
}

function discoveryPath(profileId: string, suffix = ""): string {
  return profilesPath(`/${profileId}/discovery${suffix}`);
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

export function isReviewableDiscoveryProposalState(state: string): boolean {
  return (
    state !== "Applying" &&
    (state === "ReadyForReview" || state === "PartiallyAccepted" || state === "PartiallyApplied")
  );
}

export function isPendingDiscoverySuggestion(suggestion: Pick<BusinessDiscoverySuggestionView, "reviewStatus">): boolean {
  return suggestion.reviewStatus === "Pending";
}

/** Source-backed suggestions with server validation may be bulk-accepted. */
export function isBulkAcceptEligibleSuggestion(
  suggestion: Pick<BusinessDiscoverySuggestionView, "evidenceClass" | "validationStatus" | "reviewStatus">,
): boolean {
  return (
    isPendingDiscoverySuggestion(suggestion) &&
    suggestion.validationStatus === "valid" &&
    suggestion.evidenceClass === "SourceSupported"
  );
}

export function buildBusinessDiscoveryProposalQuery(query: BusinessDiscoveryProposalQuery = {}): string {
  return appendQuery("", {
    state: query.state,
    siteRootKey: query.siteRootKey,
    culture: query.culture?.trim() || undefined,
    cultureScoped: query.cultureScoped == null ? null : query.cultureScoped ? "true" : "false",
    skip: query.skip ?? 0,
    take: query.take ?? 20,
  });
}

export function fetchBusinessDiscoveryScopes(
  profileId: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<string[]> {
  return contentStudioGet(discoveryPath(profileId, "/scopes"), getConfig, signal, fetchImpl);
}

export function preflightBusinessDiscovery(
  profileId: string,
  request: BusinessDiscoveryPreflightRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessDiscoveryPreflightResult> {
  return contentStudioSendJson(
    discoveryPath(profileId, "/preflight"),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<BusinessDiscoveryPreflightResult>;
}

export function startBusinessDiscovery(
  profileId: string,
  request: BusinessDiscoveryStartRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<GenerationJobView> {
  return contentStudioSendJson(
    discoveryPath(profileId, "/start"),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<GenerationJobView>;
}

export function fetchBusinessDiscoveryJob(
  profileId: string,
  jobId: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<GenerationJobView> {
  return contentStudioGet(discoveryPath(profileId, `/jobs/${jobId}`), getConfig, signal, fetchImpl);
}

export function cancelBusinessDiscoveryJob(
  profileId: string,
  jobId: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<GenerationJobView> {
  return contentStudioSendJson(
    discoveryPath(profileId, `/jobs/${jobId}/cancel`),
    "POST",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  ) as Promise<GenerationJobView>;
}

export function fetchBusinessDiscoveryProposals(
  profileId: string,
  query: BusinessDiscoveryProposalQuery = {},
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessDiscoveryProposalListView> {
  const qs = buildBusinessDiscoveryProposalQuery(query);
  return contentStudioGet(discoveryPath(profileId, `/proposals${qs}`), getConfig, signal, fetchImpl);
}

export function fetchBusinessDiscoveryProposal(
  profileId: string,
  proposalId: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessDiscoveryProposalView> {
  return contentStudioGet(discoveryPath(profileId, `/proposals/${proposalId}`), getConfig, signal, fetchImpl);
}

export function applyBusinessDiscoveryDecisions(
  profileId: string,
  proposalId: string,
  request: BusinessDiscoveryDecisionRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessDiscoveryProposalView> {
  return contentStudioSendJson(
    discoveryPath(profileId, `/proposals/${proposalId}/decisions`),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<BusinessDiscoveryProposalView>;
}

export function applyAcceptedBusinessDiscovery(
  profileId: string,
  proposalId: string,
  request: BusinessDiscoveryApplyRequest,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessDiscoveryProposalView> {
  return contentStudioSendJson(
    discoveryPath(profileId, `/proposals/${proposalId}/apply`),
    "POST",
    getConfig,
    request,
    signal,
    fetchImpl,
  ) as Promise<BusinessDiscoveryProposalView>;
}

export function reconcileBusinessDiscoveryApply(
  profileId: string,
  proposalId: string,
  expectedRevision: number,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<BusinessDiscoveryProposalView> {
  return contentStudioSendJson(
    appendQuery(discoveryPath(profileId, `/proposals/${proposalId}/reconcile`), { expectedRevision }),
    "POST",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  ) as Promise<BusinessDiscoveryProposalView>;
}

export interface BusinessDiscoveryJobPollingOptions {
  initialDelayMs?: number;
  maxDelayMs?: number;
  maxAttempts?: number;
  signal?: AbortSignal;
  onUpdate?: (job: GenerationJobView) => void;
}

export async function pollBusinessDiscoveryJobUntilTerminal(
  profileId: string,
  jobId: string,
  getConfig: GetConfig,
  options: BusinessDiscoveryJobPollingOptions = {},
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationJobView> {
  const initialDelayMs = options.initialDelayMs ?? 1000;
  const maxDelayMs = options.maxDelayMs ?? 8000;
  const maxAttempts = options.maxAttempts ?? 60;
  let delay = initialDelayMs;
  let last: GenerationJobView | undefined;

  for (let attempt = 0; attempt < maxAttempts; attempt++) {
    if (options.signal?.aborted) {
      throw new DOMException("Aborted", "AbortError");
    }

    last = await fetchBusinessDiscoveryJob(profileId, jobId, getConfig, options.signal, fetchImpl);
    options.onUpdate?.(last);
    if (isTerminalJobState(last.state)) {
      return last;
    }

    await sleep(delay, options.signal);
    delay = Math.min(maxDelayMs, Math.round(delay * 1.5));
  }

  if (!last) {
    throw new Error("Business discovery job polling produced no result.");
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