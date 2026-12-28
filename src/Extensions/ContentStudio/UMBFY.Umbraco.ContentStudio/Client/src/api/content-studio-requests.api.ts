import { CONTENT_STUDIO_REQUESTS_PATH } from "../constants.js";
import { contentStudioGet, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";

export type ContentRequestKind = "improve" | "translate";
export type ContentRequestState = "waiting" | "working" | "ready" | "applied" | "closed" | "failed" | "cancelled";

export interface ContentRequest {
  kind: ContentRequestKind;
  contentKey: string;
  includePagesBelow: boolean;
  culture: string;
  targetCultures: string[];
  operation: string;
  instructions: string;
  providerConnectionId: string;
  modelId: string;
  highPriority: boolean;
}

export interface ContentRequestItem {
  contentKey: string;
  pageName: string;
  culture: string;
  estimatedUsage: number;
  skippedReason?: string | null;
}

export interface ContentRequestPreview {
  items: ContentRequestItem[];
  estimatedUsage: number;
  connectionName: string;
  connectionHost: string;
  modelId: string;
  /** The models that take over, in order, when a limit is reached. */
  continuesWith: string[];
  includesBusinessContext: boolean;
  confirmationBound: string;
}

export interface ContentRequestResult {
  started: number;
  skipped: ContentRequestItem[];
}

export interface ContentRequestView {
  jobId: string;
  kind: ContentRequestKind;
  state: ContentRequestState;
  contentKey: string;
  pageName: string;
  culture: string;
  highPriority: boolean;
  background: boolean;
  stopping: boolean;
  mine: boolean;
  proposalId: string;
  /** The AI model that does or did the work. */
  aiName: string;
  /** The models that reached a limit before. */
  switchedFrom: string[];
  message?: string | null;
  createdUtc: string;
}

type Auth = () => Promise<ContentStudioAuthConfig>;

export function previewContentRequest(body: ContentRequest, auth: Auth, signal?: AbortSignal) {
  return send<ContentRequestPreview>("/preview", body, auth, signal);
}

export function startContentRequest(
  body: ContentRequest & { requestId: string; confirmationBound: string },
  auth: Auth,
  signal?: AbortSignal,
) {
  return send<ContentRequestResult>("", body, auth, signal);
}

/** Everybody's requests for one page, or the person's own requests when no page is given. */
export function fetchContentRequests(auth: Auth, contentKey?: string, signal?: AbortSignal): Promise<ContentRequestView[]> {
  const query = contentKey ? `?contentKey=${encodeURIComponent(contentKey)}` : "";
  return contentStudioGet<ContentRequestView[]>(`${CONTENT_STUDIO_REQUESTS_PATH}${query}`, auth, signal);
}

async function send<T>(path: string, body: object, auth: Auth, signal?: AbortSignal): Promise<T> {
  const result = await contentStudioSendJson<T>(`${CONTENT_STUDIO_REQUESTS_PATH}${path}`, "POST", auth, body, signal);
  if (!result) throw new Error("The server returned an empty response.");
  return result;
}
