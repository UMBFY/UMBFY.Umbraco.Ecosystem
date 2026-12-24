import { CONTENT_STUDIO_TRANSLATIONS_PATH } from "../constants.js";
import { contentStudioGet, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";
import type { GenerationJobView } from "./content-studio-jobs.api.js";
import type { PageQualityFinding } from "./content-studio-page-content.api.js";

export type TranslationSkipReason = "shared" | "copied" | "own-blocks" | "unreadable";

export interface TranslationRequest {
  siteRootKey: string;
  contentKey: string;
  sourceCulture: string;
  targetCulture: string;
  providerConnectionId: string;
  modelId: string;
  replaceExisting: boolean;
}

export interface TranslationSkipped {
  groupName: string;
  name: string;
  reason: TranslationSkipReason;
}

export interface TranslationPreview {
  pageName: string;
  textsToTranslate: number;
  missingTexts: number;
  outdatedTexts: number;
  existingTexts: number;
  skipped: TranslationSkipped[];
  estimatedUsage: number;
  /** The models that take over, in order, when a limit is reached. */
  continuesWith: string[];
  confirmationBound: string;
}

export interface TranslationText {
  id: string;
  groupId: string;
  groupName: string;
  name: string;
  kind: string;
  source: string;
  existing: string;
  translation: string;
  /** Improvements only: every language shows this text. */
  shared: boolean;
  failureMessage?: string | null;
  findings: PageQualityFinding[];
}

export interface TranslationView {
  proposalId: string;
  proposalRevision: number;
  state: string;
  contentKey: string;
  sourceCulture: string;
  targetCulture: string;
  /** Better text in the same language, instead of a translation. */
  improvement: boolean;
  texts: TranslationText[];
  changedTextIds: string[];
  appliedTextIds: string[];
}

type Auth = () => Promise<ContentStudioAuthConfig>;

export function previewTranslation(body: TranslationRequest, auth: Auth, signal?: AbortSignal) {
  return send<TranslationPreview>("/preview", body, auth, signal);
}

export function startTranslation(
  body: TranslationRequest & { confirmationBound: string; idempotencyKey: string },
  auth: Auth,
  signal?: AbortSignal,
) {
  return send<GenerationJobView>("", body, auth, signal);
}

export function fetchTranslation(proposalId: string, auth: Auth, signal?: AbortSignal): Promise<TranslationView> {
  return contentStudioGet<TranslationView>(`${CONTENT_STUDIO_TRANSLATIONS_PATH}/${proposalId}`, auth, signal);
}

export function applyTranslation(
  proposalId: string,
  body: { expectedRevision: number; acceptedTextIds: string[] },
  auth: Auth,
  signal?: AbortSignal,
) {
  return send<TranslationView>(`/${proposalId}/apply`, body, auth, signal);
}

export function rejectTranslation(proposalId: string, expectedRevision: number, auth: Auth, signal?: AbortSignal) {
  return send<TranslationView>(`/${proposalId}/reject`, { expectedRevision }, auth, signal);
}

async function send<T>(path: string, body: object, auth: Auth, signal?: AbortSignal): Promise<T> {
  const result = await contentStudioSendJson<T>(`${CONTENT_STUDIO_TRANSLATIONS_PATH}${path}`, "POST", auth, body, signal);
  if (!result) throw new Error("The server returned an empty response.");
  return result;
}
