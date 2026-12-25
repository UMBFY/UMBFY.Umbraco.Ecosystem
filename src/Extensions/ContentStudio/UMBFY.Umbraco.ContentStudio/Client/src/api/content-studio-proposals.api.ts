import { CONTENT_STUDIO_AI_PROPOSALS_PATH } from "../constants.js";
import { contentStudioGet, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";

export interface ProposalHealthImpactNote {
  role: string;
  propertyAlias: string;
  note: string;
}

export interface ProposalItemView {
  id: string;
  role: string;
  propertyTypeKey: string;
  propertyAlias: string;
  culture: string;
  editorKind: string;
  bindingFingerprint: string;
  beforeValueHash: string;
  beforeValue?: string | null;
  proposedValue?: string | null;
  itemState: string;
  unsupportedReason?: string | null;
  rationale?: string | null;
  sortOrder: number;
  decision?: string | null;
  decidedBy?: string | null;
  decidedUtc?: string | null;
  canAccept: boolean;
  canReject: boolean;
  canClear: boolean;
}

/** Set when a proposal has its own review screen. Text proposals have none. */
export type ProposalReviewKind = "page-plan" | "page-content" | "page-text" | "translation" | "picture" | "field-mapping";

export interface ProposalView {
  id: string;
  jobId: string;
  state: string;
  revision: number;
  siteRootKey: string;
  contentKey: string;
  culture: string;
  contentVersionId: string;
  schemaFingerprint: string;
  mappingRevision: number;
  promptTemplateVersion: string;
  reviewKind?: ProposalReviewKind | null;
  providerId: string;
  modelId: string;
  correlationId: string;
  createdUtc: string;
  expiresUtc: string;
  requestedByPrincipalKey: string;
  staleReason?: string | null;
  healthImpactNotes: ProposalHealthImpactNote[];
  items: ProposalItemView[];
}

export interface ProposalSummaryView {
  id: string;
  jobId: string;
  state: string;
  siteRootKey: string;
  contentKey: string;
  culture: string;
  createdUtc: string;
  expiresUtc: string;
  reviewKind?: ProposalReviewKind | null;
  itemCount: number;
  pendingCount: number;
  acceptedCount: number;
  rejectedCount: number;
}

export interface ProposalListView {
  items: ProposalSummaryView[];
  total: number;
  skip: number;
  take: number;
}

export interface ProposalDecisionRequest {
  expectedRevision: number;
  itemId?: string;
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

async function decide(
  path: string,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  body: ProposalDecisionRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ProposalView> {
  const result = await contentStudioSendJson<ProposalView>(path, "POST", getConfig, body, signal, fetchImpl);
  if (!result) throw new Error("Empty proposal response");
  return result;
}

export async function fetchProposals(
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
): Promise<ProposalListView> {
  return contentStudioGet<ProposalListView>(
    withQuery(CONTENT_STUDIO_AI_PROPOSALS_PATH, {
      siteRootKey: query.siteRootKey,
      contentKey: query.contentKey,
      state: query.state,
      // Empty culture is omitted; cultureScoped=true alone means explicit invariant/shared-only.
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

export async function fetchProposal(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ProposalView> {
  return contentStudioGet<ProposalView>(`${CONTENT_STUDIO_AI_PROPOSALS_PATH}/${id}`, getConfig, signal, fetchImpl);
}

export async function acceptProposalItem(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  proposalId: string,
  itemId: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ProposalView> {
  return decide(
    `${CONTENT_STUDIO_AI_PROPOSALS_PATH}/${proposalId}/items/${itemId}/accept`,
    getConfig,
    { expectedRevision, itemId },
    signal,
    fetchImpl,
  );
}

export async function rejectProposalItem(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  proposalId: string,
  itemId: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ProposalView> {
  return decide(
    `${CONTENT_STUDIO_AI_PROPOSALS_PATH}/${proposalId}/items/${itemId}/reject`,
    getConfig,
    { expectedRevision, itemId },
    signal,
    fetchImpl,
  );
}

export async function clearProposalItemDecision(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  proposalId: string,
  itemId: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ProposalView> {
  return decide(
    `${CONTENT_STUDIO_AI_PROPOSALS_PATH}/${proposalId}/items/${itemId}/clear`,
    getConfig,
    { expectedRevision, itemId },
    signal,
    fetchImpl,
  );
}

export async function acceptAllProposalItems(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  proposalId: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ProposalView> {
  return decide(
    `${CONTENT_STUDIO_AI_PROPOSALS_PATH}/${proposalId}/accept-all`,
    getConfig,
    { expectedRevision },
    signal,
    fetchImpl,
  );
}

export async function rejectProposal(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  proposalId: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ProposalView> {
  return decide(
    `${CONTENT_STUDIO_AI_PROPOSALS_PATH}/${proposalId}/reject`,
    getConfig,
    { expectedRevision },
    signal,
    fetchImpl,
  );
}

/** Plain-text / sanitised display helper — never injects HTML. */
export function proposalValueAsText(value: string | null | undefined): string {
  if (!value) return "";
  const template = document.createElement("template");
  template.innerHTML = value;
  return template.content.textContent ?? "";
}
