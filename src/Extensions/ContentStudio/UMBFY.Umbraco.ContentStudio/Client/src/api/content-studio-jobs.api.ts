import { CONTENT_STUDIO_AI_JOBS_PATH } from "../constants.js";
import { contentStudioGet, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";

export type GenerationJobState = "Queued" | "Running" | "Completed" | "Failed" | "Cancelled" | string;

export interface GenerationJobView {
  id: string;
  state: GenerationJobState;
  revision: number;
  siteRootKey: string;
  contentKey: string;
  culture: string;
  scopeKind: string;
  jobType: string;
  requestedRoles: string[];
  requestedByPrincipalKey: string;
  providerConnectionId: string;
  providerId: string;
  modelId: string;
  idempotencyKey: string;
  attemptCount: number;
  maxAttempts: number;
  cancelRequested: boolean;
  failureKind?: string | null;
  failureMessage?: string | null;
  estimatedUsage: number;
  actualUsage: number;
  usageEstimated: boolean;
  correlationId: string;
  proposalId: string;
  createdUtc: string;
  startedUtc?: string | null;
  completedUtc?: string | null;
  expiresUtc: string;
}

export interface GenerationJobListView {
  items: GenerationJobView[];
  total: number;
  skip: number;
  take: number;
}

export interface GenerationJobSubmitRequest {
  siteRootKey: string;
  contentKey: string;
  culture?: string;
  scopeKind?: string;
  jobType?: string;
  requestedRoles?: string[];
  providerConnectionId: string;
  providerId?: string;
  modelId?: string;
  contentVersionId?: string;
  schemaFingerprint?: string;
  mappingRevision?: number;
  idempotencyKey?: string;
  estimatedUsage?: number;
  brief?: string;
  confirmationBound?: string;
  includeBusinessContext?: boolean;
  generationObjective?: string;
  excludedKnowledgeSourceIds?: string[];
  audienceHint?: string;
}

export interface GenerationJobEstimate {
  estimatedUsage: number;
  requiresConfirmation: boolean;
  /** The models that take over, in order, when a limit is reached. */
  continuesWith: string[];
  confirmationBound: string;
  expiresUtc: string;
}

function withQuery(path: string, query: Record<string, string | number | undefined | null>): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === null || value === "") continue;
    params.set(key, String(value));
  }
  const qs = params.toString();
  return qs ? `${path}?${qs}` : path;
}

export async function fetchGenerationJobs(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  query: {
    siteRootKey?: string;
    contentKey?: string;
    state?: string;
    /** Selected culture; empty string is omitted — use cultureScoped alone for invariant-only. */
    culture?: string | null;
    /** When true, apply culture before pagination (cultureScoped alone ⇒ invariant/blank-only). */
    cultureScoped?: boolean | null;
    skip?: number;
    take?: number;
  } = {},
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationJobListView> {
  return contentStudioGet<GenerationJobListView>(
    withQuery(CONTENT_STUDIO_AI_JOBS_PATH, {
      siteRootKey: query.siteRootKey,
      contentKey: query.contentKey,
      state: query.state,
      culture: query.culture?.trim() || undefined,
      cultureScoped: query.cultureScoped == null ? null : query.cultureScoped ? "true" : "false",
      skip: query.skip,
      take: query.take,
    }),
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchGenerationJob(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationJobView> {
  return contentStudioGet<GenerationJobView>(`${CONTENT_STUDIO_AI_JOBS_PATH}/${id}`, getConfig, signal, fetchImpl);
}

export async function estimateGenerationJob(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  body: GenerationJobSubmitRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationJobEstimate> {
  const result = await contentStudioSendJson<GenerationJobEstimate>(
    `${CONTENT_STUDIO_AI_JOBS_PATH}/estimate`,
    "POST",
    getConfig,
    body,
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty estimate response");
  return result;
}

export async function submitGenerationJob(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  body: GenerationJobSubmitRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationJobView> {
  const result = await contentStudioSendJson<GenerationJobView>(
    CONTENT_STUDIO_AI_JOBS_PATH,
    "POST",
    getConfig,
    body,
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty job response");
  return result;
}

export async function cancelGenerationJob(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationJobView> {
  const result = await contentStudioSendJson<GenerationJobView>(
    `${CONTENT_STUDIO_AI_JOBS_PATH}/${id}/cancel`,
    "POST",
    getConfig,
    undefined,
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty cancel response");
  return result;
}

export function isTerminalJobState(state: string): boolean {
  return state === "Completed" || state === "Failed" || state === "Cancelled";
}

export function isCancellableJobState(state: string, cancelRequested: boolean): boolean {
  return (state === "Queued" || state === "Running") && !cancelRequested;
}

/** Creates a client-side idempotency key (server also derives one when omitted). */
export function createJobIdempotencyKey(): string {
  if (typeof crypto !== "undefined" && "randomUUID" in crypto) {
    return crypto.randomUUID().replace(/-/g, "");
  }
  return `${Date.now().toString(16)}${Math.random().toString(16).slice(2)}`.slice(0, 32);
}
