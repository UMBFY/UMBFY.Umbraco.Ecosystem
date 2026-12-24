import {
  CONTENT_STUDIO_AI_CONNECTIONS_PATH,
  CONTENT_STUDIO_AI_CONSENT_PATH,
} from "../constants.js";
import {
  contentStudioGet,
  contentStudioSendJson,
  ContentStudioRequestError,
  requestErrorKind,
  type ContentStudioAuthConfig,
  type ContentStudioRequestErrorKind,
} from "./content-studio-http.js";

export type { ContentStudioAuthConfig, ContentStudioRequestErrorKind as ContentStudioAiConnectionsErrorKind };
export { ContentStudioRequestError, requestErrorKind as aiConnectionsErrorKind };

export interface AiConnectionView {
  id: string;
  providerId: string;
  providerDisplayName?: string | null;
  providerInstalled: boolean;
  displayName: string;
  enabled: boolean;
  endpointHost: string;
  endpointBaseUrl: string;
  modelId: string;
  /** The text models that jobs may use, its own one first. */
  allowedModels: string[];
  /** The picture models that jobs may use. */
  allowedPictureModels: string[];
  authenticationMode: string;
  settings: Record<string, string>;
  credentialState: string;
  credentialRotatedUtc?: string | null;
  credentialRotatedBy?: string | null;
  status: string;
  statusReason?: string | null;
  siteScopeKey: string;
  ownerUserKey?: string;
  oauthStatus?: string | null;
  planUsageAuthorized?: boolean | null;
  revision: number;
  createdUtc: string;
  createdBy: string;
  updatedUtc: string;
  updatedBy: string;
}

export interface AiKeyRingHealth {
  state: string;
  message: string;
  keyRingFingerprint?: string | null;
  checkedUtc: string;
  credentialOperationsAllowed: boolean;
}

export interface AiConnectionWriteRequest {
  providerId?: string;
  displayName?: string;
  endpointBaseUrl?: string;
  modelId?: string;
  /** Left out: the stored list stays. */
  allowedModels?: string[];
  allowedPictureModels?: string[];
  authenticationMode?: string;
  settings?: Record<string, string>;
  siteScopeKey?: string;
  enabled?: boolean;
  expectedRevision?: number;
  /** Write-only. Never read back from the API. */
  secret?: string;
}

export interface AiCredentialWriteRequest {
  secret?: string;
  expectedRevision?: number;
}

export interface AiConnectionTestResult {
  connectionId: string;
  healthy: boolean;
  message?: string | null;
  errorKind?: string | null;
  testedUtc: string;
}

export interface AiModelOption {
  modelId: string;
  displayName: string;
  capabilityTags: string[];
  billing: "Unknown" | "Free" | "Paid" | "OwnServer";
  /** For one million tokens, as reported by the service. */
  price?: { inputPerMillion: number; outputPerMillion: number; currency: string } | null;
}

export interface AiModelDiscoveryResult {
  connectionId: string;
  models: AiModelOption[];
  message?: string | null;
  errorKind?: string | null;
}

export interface AiConsentPolicyView {
  policyVersion: string;
  title: string;
  paragraphs: string[];
  acknowledgement: string;
  dataCategories: Array<{ id: string; label: string }>;
  neverSent: string[];
}

export interface AiConsentView {
  id: string;
  connectionId: string;
  siteRootKey: string;
  providerDestinationHost: string;
  dataCategories: string[];
  policyVersion: string;
  acknowledgedBy: string;
  acknowledgedUtc: string;
  active: boolean;
  revoked: boolean;
  revokedBy?: string | null;
  revokedUtc?: string | null;
  invalidatedReason?: string | null;
  revision: number;
}

export interface AiConsentGrantRequest {
  connectionId: string;
  siteRootKey?: string;
  dataCategories?: string[];
  policyVersion?: string;
  acknowledged: boolean;
}

export async function fetchAiConnections(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConnectionView[]> {
  return contentStudioGet(CONTENT_STUDIO_AI_CONNECTIONS_PATH, getConfig, signal, fetchImpl);
}

export async function fetchAiKeyRingHealth(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiKeyRingHealth> {
  return contentStudioGet(`${CONTENT_STUDIO_AI_CONNECTIONS_PATH}/key-ring`, getConfig, signal, fetchImpl);
}

export async function createAiConnection(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  body: AiConnectionWriteRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConnectionView> {
  const created = await contentStudioSendJson<AiConnectionView>(
    CONTENT_STUDIO_AI_CONNECTIONS_PATH,
    "POST",
    getConfig,
    body,
    signal,
    fetchImpl,
  );
  if (!created) throw new ContentStudioRequestError(500, CONTENT_STUDIO_AI_CONNECTIONS_PATH);
  return created;
}

export async function updateAiConnection(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  body: AiConnectionWriteRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConnectionView> {
  const path = `${CONTENT_STUDIO_AI_CONNECTIONS_PATH}/${id}`;
  const updated = await contentStudioSendJson<AiConnectionView>(path, "PUT", getConfig, body, signal, fetchImpl);
  if (!updated) throw new ContentStudioRequestError(500, path);
  return updated;
}

export async function setAiConnectionEnabled(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  enabled: boolean,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConnectionView> {
  const path = `${CONTENT_STUDIO_AI_CONNECTIONS_PATH}/${id}/${enabled ? "enable" : "disable"}?expectedRevision=${expectedRevision}`;
  const updated = await contentStudioSendJson<AiConnectionView>(path, "POST", getConfig, undefined, signal, fetchImpl);
  if (!updated) throw new ContentStudioRequestError(500, path);
  return updated;
}

export async function deleteAiConnection(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<void> {
  const path = `${CONTENT_STUDIO_AI_CONNECTIONS_PATH}/${id}?expectedRevision=${expectedRevision}`;
  await contentStudioSendJson(path, "DELETE", getConfig, undefined, signal, fetchImpl);
}

export async function replaceAiCredential(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  body: AiCredentialWriteRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConnectionView> {
  const path = `${CONTENT_STUDIO_AI_CONNECTIONS_PATH}/${id}/credential`;
  const updated = await contentStudioSendJson<AiConnectionView>(path, "PUT", getConfig, body, signal, fetchImpl);
  if (!updated) throw new ContentStudioRequestError(500, path);
  return updated;
}

export async function deleteAiCredential(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConnectionView> {
  const path = `${CONTENT_STUDIO_AI_CONNECTIONS_PATH}/${id}/credential?expectedRevision=${expectedRevision}`;
  const updated = await contentStudioSendJson<AiConnectionView>(path, "DELETE", getConfig, undefined, signal, fetchImpl);
  if (!updated) throw new ContentStudioRequestError(500, path);
  return updated;
}

export async function testAiConnection(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConnectionTestResult> {
  const path = `${CONTENT_STUDIO_AI_CONNECTIONS_PATH}/${id}/test`;
  const result = await contentStudioSendJson<AiConnectionTestResult>(path, "POST", getConfig, undefined, signal, fetchImpl);
  if (!result) throw new ContentStudioRequestError(500, path);
  return result;
}

export async function discoverAiModels(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiModelDiscoveryResult> {
  const path = `${CONTENT_STUDIO_AI_CONNECTIONS_PATH}/${id}/models`;
  const result = await contentStudioSendJson<AiModelDiscoveryResult>(path, "POST", getConfig, undefined, signal, fetchImpl);
  if (!result) throw new ContentStudioRequestError(500, path);
  return result;
}

export async function fetchAiConsentPolicy(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConsentPolicyView> {
  return contentStudioGet(`${CONTENT_STUDIO_AI_CONSENT_PATH}/policy`, getConfig, signal, fetchImpl);
}

export async function fetchAiConsents(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  connectionId?: string,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConsentView[]> {
  const qs = connectionId ? `?connectionId=${encodeURIComponent(connectionId)}` : "";
  return contentStudioGet(`${CONTENT_STUDIO_AI_CONSENT_PATH}${qs}`, getConfig, signal, fetchImpl);
}

export async function grantAiConsent(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  body: AiConsentGrantRequest,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConsentView> {
  const created = await contentStudioSendJson<AiConsentView>(
    CONTENT_STUDIO_AI_CONSENT_PATH,
    "POST",
    getConfig,
    body,
    signal,
    fetchImpl,
  );
  if (!created) throw new ContentStudioRequestError(500, CONTENT_STUDIO_AI_CONSENT_PATH);
  return created;
}

export async function revokeAiConsent(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  id: string,
  expectedRevision: number,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AiConsentView> {
  const path = `${CONTENT_STUDIO_AI_CONSENT_PATH}/${id}/revoke?expectedRevision=${expectedRevision}`;
  const updated = await contentStudioSendJson<AiConsentView>(path, "POST", getConfig, undefined, signal, fetchImpl);
  if (!updated) throw new ContentStudioRequestError(500, path);
  return updated;
}
