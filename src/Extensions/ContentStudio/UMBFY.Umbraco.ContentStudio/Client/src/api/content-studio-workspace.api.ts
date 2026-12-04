import {
  CONTENT_STUDIO_AI_WORKSPACE_PLAN_PATH,
  CONTENT_STUDIO_AI_WORKSPACE_READINESS_PATH,
} from "../constants.js";
import { contentStudioGet, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";

export type GenerationWorkspaceOperation =
  | "generate"
  | "improve"
  | "seo"
  | "social"
  | "health-remediate"
  | string;

export interface GenerationReadinessIssue {
  code: string;
  message: string;
  remedy?: string | null;
}

export interface GenerationReadinessView {
  contentKey: string;
  siteRootKey: string;
  culture: string;
  ready: boolean;
  documentSaved: boolean;
  canBrowse: boolean;
  canUpdate: boolean;
  jobsEnabled: boolean;
  providerInstalled: boolean;
  connectionAvailable: boolean;
  credentialConfigured: boolean;
  consentRecorded: boolean;
  keyRingHealthy: boolean;
  hasWriteEligibleMappings: boolean;
  contentVersionId: string;
  schemaFingerprint: string;
  mappingRevision: number;
  issues: GenerationReadinessIssue[];
  supportedOperations: string[];
}

export interface GenerationPlanPreviewItem {
  role: string;
  propertyTypeKey: string;
  propertyAlias: string;
  label: string;
  editorKind: string;
  bindingFingerprint: string;
  mandatory: boolean;
  maxChars?: number | null;
  currentValuePreview?: string | null;
  supported: boolean;
}

export interface GenerationUnsupportedTarget {
  role: string;
  propertyAlias?: string | null;
  reason: string;
}

export interface GenerationPlanPreviewView {
  operation: string;
  scopeKind: string;
  contentKey: string;
  contentTypeAlias: string;
  culture: string;
  contentVersionId: string;
  contentUpdateUtc?: string | null;
  schemaFingerprint: string;
  mappingRevision: number;
  items: GenerationPlanPreviewItem[];
  unsupported: GenerationUnsupportedTarget[];
}

export interface GenerationPlanPreviewRequest {
  siteRootKey: string;
  contentKey: string;
  culture?: string;
  operation?: GenerationWorkspaceOperation;
  requestedRoles?: string[];
}

function withQuery(path: string, query: Record<string, string | number | undefined | string[]>): string {
  const params = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value === undefined || value === "") continue;
    if (Array.isArray(value)) {
      for (const entry of value) params.append(key, entry);
      continue;
    }
    params.set(key, String(value));
  }
  const qs = params.toString();
  return qs ? `${path}?${qs}` : path;
}

export async function fetchGenerationReadiness(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  query: { contentKey: string; siteRootKey: string; culture?: string },
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationReadinessView> {
  return contentStudioGet<GenerationReadinessView>(
    withQuery(CONTENT_STUDIO_AI_WORKSPACE_READINESS_PATH, {
      contentKey: query.contentKey,
      siteRootKey: query.siteRootKey,
      culture: query.culture,
    }),
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function fetchGenerationPlanPreview(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  query: {
    contentKey: string;
    siteRootKey: string;
    culture?: string;
    operation?: string;
    roles?: string[];
  },
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationPlanPreviewView> {
  return contentStudioGet<GenerationPlanPreviewView>(
    withQuery(CONTENT_STUDIO_AI_WORKSPACE_PLAN_PATH, {
      contentKey: query.contentKey,
      siteRootKey: query.siteRootKey,
      culture: query.culture,
      operation: query.operation,
      roles: query.roles,
    }),
    getConfig,
    signal,
    fetchImpl,
  );
}

export async function postGenerationPlanPreview(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  body: GenerationPlanPreviewRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<GenerationPlanPreviewView> {
  const result = await contentStudioSendJson<GenerationPlanPreviewView>(
    CONTENT_STUDIO_AI_WORKSPACE_PLAN_PATH,
    "POST",
    getConfig,
    body,
    signal,
    fetchImpl,
  );
  if (!result) throw new Error("Empty plan preview response");
  return result;
}
