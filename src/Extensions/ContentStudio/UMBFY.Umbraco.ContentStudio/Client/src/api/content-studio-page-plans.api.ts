import { CONTENT_STUDIO_PAGE_PLANS_PATH } from "../constants.js";
import {
  contentStudioGet,
  contentStudioSendJson,
  type ContentStudioAuthConfig,
} from "./content-studio-http.js";
import type { GenerationJobEstimate, GenerationJobView } from "./content-studio-jobs.api.js";

export type PagePlanIntentKind = "new-page" | "improve-existing";

export type PagePlanSectionAction =
  | "propose-new"
  | "preserve"
  | "improve"
  | "reorder"
  | "recommend-removal";

export interface PagePlanSection {
  clientTempId: string;
  sortOrder: number;
  purpose: string;
  contentElementTypeKey: string;
  contentElementTypeName?: string;
  contentElementTypeAlias?: string;
  targetPropertyTypeKey?: string | null;
  targetDataTypeKey?: string | null;
  placementKind: string;
  areaKey?: string | null;
  parentClientTempId?: string | null;
  columnSpan?: number | null;
  rowSpan?: number | null;
  settingsElementTypeKey?: string | null;
  action: PagePlanSectionAction | string;
  selectionRationale?: string;
  requiredSettings?: string[];
  requiredReferences?: string[];
  unresolvedRequirements?: string[];
}

export interface PagePlanDocument {
  lifecycleState: string;
  schemaFingerprint: string;
  siteRootKey: string;
  culture: string;
  intentKind: string;
  pageName?: string;
  pageObjective?: string;
  targetAudience?: string;
  seoIntent?: string;
  targetDocumentTypeKey: string;
  targetPropertyTypeKey?: string | null;
  targetDataTypeKey?: string | null;
  parentDocumentKey?: string | null;
  existingDocumentKey?: string | null;
  referenceDocumentKey?: string | null;
  executableComposition: boolean;
  sections: PagePlanSection[];
  validationWarnings?: string[];
  unresolvedRequirements?: string[];
}

export interface PagePlanView {
  jobId: string;
  proposalId: string;
  proposalRevision: number;
  jobState: string;
  plan?: PagePlanDocument | null;
  failureKind?: string | null;
  failureMessage?: string | null;
}

export interface PagePlanCapabilities {
  improveExistingEnabled: boolean;
  improveExistingStatus: string;
  improveExistingMessage: string;
}

export interface PagePlanSubmitRequest {
  siteRootKey: string;
  culture?: string;
  intentKind: PagePlanIntentKind;
  pageName?: string;
  pageObjective?: string;
  targetAudience?: string;
  brief?: string;
  parentDocumentKey?: string;
  existingDocumentKey?: string;
  referenceDocumentKey?: string;
  targetDocumentTypeKey: string;
  targetPropertyTypeKey?: string;
  preferredComponentKeys?: string[];
  providerConnectionId: string;
  providerId?: string;
  modelId?: string;
  idempotencyKey?: string;
  schemaFingerprint?: string;
  includeBusinessContext?: boolean;
  confirmationBound?: string;
}

export interface PagePlanEstimateRequest {
  pageName?: string;
  referenceDocumentKey?: string;
  schemaFingerprint?: string;
  siteRootKey: string;
  culture?: string;
  intentKind: PagePlanIntentKind;
  parentDocumentKey?: string;
  existingDocumentKey?: string;
  targetDocumentTypeKey: string;
  targetPropertyTypeKey?: string;
  providerConnectionId: string;
  providerId?: string;
  modelId?: string;
  includeBusinessContext?: boolean;
  brief?: string;
  pageObjective?: string;
  targetAudience?: string;
  preferredComponentKeys?: string[];
}

export async function fetchPagePlanCapabilities(
  auth: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<PagePlanCapabilities> {
  return contentStudioGet<PagePlanCapabilities>(`${CONTENT_STUDIO_PAGE_PLANS_PATH}/capabilities`, auth, signal);
}

export async function estimatePagePlan(
  body: PagePlanEstimateRequest,
  auth: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<GenerationJobEstimate> {
  const result = await contentStudioSendJson<GenerationJobEstimate>(
    `${CONTENT_STUDIO_PAGE_PLANS_PATH}/estimate`,
    "POST",
    auth,
    body,
    signal,
  );
  if (!result) throw new Error("Page plan estimate returned an empty response.");
  return result;
}

export async function startPagePlan(
  body: PagePlanSubmitRequest,
  auth: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<GenerationJobView> {
  const result = await contentStudioSendJson<GenerationJobView>(
    CONTENT_STUDIO_PAGE_PLANS_PATH,
    "POST",
    auth,
    body,
    signal,
  );
  if (!result) throw new Error("Page plan start returned an empty response.");
  return result;
}

export async function fetchPagePlanJob(
  jobId: string,
  auth: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<GenerationJobView> {
  return contentStudioGet<GenerationJobView>(`${CONTENT_STUDIO_PAGE_PLANS_PATH}/jobs/${jobId}`, auth, signal);
}

export async function cancelPagePlanJob(
  jobId: string,
  auth: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<GenerationJobView> {
  const result = await contentStudioSendJson<GenerationJobView>(
    `${CONTENT_STUDIO_PAGE_PLANS_PATH}/jobs/${jobId}/cancel`,
    "POST",
    auth,
    {},
    signal,
  );
  if (!result) throw new Error("Page plan cancel returned an empty response.");
  return result;
}

export async function fetchPagePlan(
  proposalId: string,
  auth: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<PagePlanView> {
  return contentStudioGet<PagePlanView>(`${CONTENT_STUDIO_PAGE_PLANS_PATH}/${proposalId}`, auth, signal);
}

export async function validatePagePlanEdit(
  proposalId: string,
  sections: PagePlanSection[],
  expectedRevision: number,
  auth: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<PagePlanView> {
  const result = await contentStudioSendJson<PagePlanView>(
    `${CONTENT_STUDIO_PAGE_PLANS_PATH}/${proposalId}/validate-edit`,
    "POST",
    auth,
    { proposalId, expectedRevision, sections },
    signal,
  );
  if (!result) throw new Error("Page plan validate-edit returned an empty response.");
  return result;
}

export async function approvePagePlan(
  proposalId: string,
  expectedRevision: number,
  auth: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
): Promise<PagePlanView> {
  const result = await contentStudioSendJson<PagePlanView>(
    `${CONTENT_STUDIO_PAGE_PLANS_PATH}/${proposalId}/approve?expectedRevision=${expectedRevision}`,
    "POST",
    auth,
    {},
    signal,
  );
  if (!result) throw new Error("Page plan approve returned an empty response.");
  return result;
}
