import { CONTENT_STUDIO_AI_APPLY_PATH } from "../constants.js";
import { contentStudioGet, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";

export interface ApplyConflictView {
  code: string;
  message: string;
  proposalItemId?: string | null;
  propertyAlias?: string | null;
}

export interface ApplyPreflightView {
  proposalId: string;
  proposalRevision: number;
  contentKey: string;
  culture: string;
  acceptedCount: number;
  canApply: boolean;
  draftOnly: boolean;
  blockingReason?: string | null;
  conflicts: ApplyConflictView[];
}

export interface ApplyItemOutcomeView {
  id: string;
  proposalItemId: string;
  propertyAlias: string;
  role: string;
  culture: string;
  itemOutcome: string;
  beforeValueHash: string;
  afterValueHash: string;
  hasRetainedValues: boolean;
}

export interface ApplyOutcomeView {
  applyId: string;
  kind: string;
  outcome: string;
  proposalId: string;
  proposalRevision: number;
  contentKey: string;
  culture: string;
  beforeContentVersionId: string;
  afterContentVersionId: string;
  bookkeepingIncomplete: boolean;
  valuesRetained: boolean;
  revertAvailableUntilUtc?: string | null;
  revertAvailable: boolean;
  createdUtc: string;
  completedUtc?: string | null;
  failureKind?: string | null;
  failureMessage?: string | null;
  items: ApplyItemOutcomeView[];
  idempotentReplay: boolean;
}

export interface RevertFieldView {
  applyItemId: string;
  propertyAlias: string;
  role: string;
  eligible: boolean;
  conflict: boolean;
  reason?: string | null;
}

export interface RevertAvailabilityView {
  applyId: string;
  available: boolean;
  valuesRetained: boolean;
  revertAvailableUntilUtc?: string | null;
  unavailableReason?: string | null;
  eligibleCount: number;
  conflictCount: number;
  fields: RevertFieldView[];
}

export interface RevertPreflightView {
  applyId: string;
  canRevert: boolean;
  draftOnly: boolean;
  blockingReason?: string | null;
  availability: RevertAvailabilityView;
}

export interface ApplyHistoryView {
  items: ApplyOutcomeView[];
  total: number;
  skip: number;
  take: number;
}

export async function fetchApplyPreflight(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  proposalId: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ApplyPreflightView> {
  const result = await contentStudioSendJson<ApplyPreflightView>(
    `${CONTENT_STUDIO_AI_APPLY_PATH}/proposals/${proposalId}/preflight`,
    "POST",
    getConfig,
    { expectedRevision },
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty apply preflight response");
  return result;
}

export async function applyProposal(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  proposalId: string,
  expectedRevision: number,
  idempotencyKey?: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ApplyOutcomeView> {
  const result = await contentStudioSendJson<ApplyOutcomeView>(
    `${CONTENT_STUDIO_AI_APPLY_PATH}/proposals/${proposalId}`,
    "POST",
    getConfig,
    { expectedRevision, idempotencyKey },
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty apply response");
  return result;
}

export async function fetchApplyOutcome(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  applyId: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ApplyOutcomeView> {
  return contentStudioGet<ApplyOutcomeView>(
    `${CONTENT_STUDIO_AI_APPLY_PATH}/${applyId}`,
    getConfig,
    signal,
    fetchImpl,
  );
}

/** Completes package bookkeeping when draft already matches applied values. Does not write content. */
export async function reconcileApplyBookkeeping(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  applyId: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ApplyOutcomeView> {
  const result = await contentStudioSendJson<ApplyOutcomeView>(
    `${CONTENT_STUDIO_AI_APPLY_PATH}/${applyId}/reconcile-bookkeeping`,
    "POST",
    getConfig,
    {},
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty reconcile-bookkeeping response");
  return result;
}

export async function fetchApplyHistory(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  query: { contentKey?: string; proposalId?: string; skip?: number; take?: number } = {},
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ApplyHistoryView> {
  const params = new URLSearchParams();
  if (query.contentKey) params.set("contentKey", query.contentKey);
  if (query.proposalId) params.set("proposalId", query.proposalId);
  if (query.skip !== undefined) params.set("skip", String(query.skip));
  if (query.take !== undefined) params.set("take", String(query.take));
  const qs = params.toString();
  return contentStudioGet<ApplyHistoryView>(
    qs ? `${CONTENT_STUDIO_AI_APPLY_PATH}/history?${qs}` : `${CONTENT_STUDIO_AI_APPLY_PATH}/history`,
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchRevertAvailability(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  applyId: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<RevertAvailabilityView> {
  return contentStudioGet<RevertAvailabilityView>(
    `${CONTENT_STUDIO_AI_APPLY_PATH}/${applyId}/revert/availability`,
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchRevertPreflight(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  applyId: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<RevertPreflightView> {
  const result = await contentStudioSendJson<RevertPreflightView>(
    `${CONTENT_STUDIO_AI_APPLY_PATH}/${applyId}/revert/preflight`,
    "POST",
    getConfig,
    {},
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty revert preflight response");
  return result;
}

export async function revertApply(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  applyId: string,
  idempotencyKey?: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ApplyOutcomeView> {
  const result = await contentStudioSendJson<ApplyOutcomeView>(
    `${CONTENT_STUDIO_AI_APPLY_PATH}/${applyId}/revert`,
    "POST",
    getConfig,
    { idempotencyKey },
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty revert response");
  return result;
}

export function createApplyIdempotencyKey(proposalId: string, revision: number): string {
  return `apply:${proposalId.replace(/-/g, "")}:${revision}:${crypto.randomUUID()}`;
}
