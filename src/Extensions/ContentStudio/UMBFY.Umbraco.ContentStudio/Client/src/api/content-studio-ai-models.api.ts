import { CONTENT_STUDIO_AI_MODELS_PATH } from "../constants.js";
import { contentStudioGet, contentStudioSendJson, type ContentStudioAuthConfig } from "./content-studio-http.js";

/** The kinds of work that can each have their own AI model. */
export type AiTask = "page" | "improve" | "translate" | "picture";

export const AI_TASKS: readonly AiTask[] = ["page", "improve", "translate", "picture"];

export interface AiModelChoice {
  connectionId: string;
  modelId: string;
}

/** One model that a person can choose for a job. */
export interface AiJobModel extends AiModelChoice {
  connectionName: string;
  host: string;
  picture: boolean;
  /** False for a personal connection, which cannot be a default. */
  shared: boolean;
}

export interface AiChoices {
  options: AiJobModel[];
  /** In the order of use: the default first, then what continues when a limit is reached. Empty: nobody chose. */
  tasks: Record<AiTask, AiModelChoice[]>;
  defaults: Record<AiTask, AiModelChoice | null>;
  revision: number;
  /** Why there is no text model to choose from. */
  blocked?: "no-connection" | "consent" | null;
}

/** An installed AI package. */
export interface AiConnector {
  providerId: string;
  displayName: string;
  description?: string | null;
  enabled: boolean;
  connections: number;
}

type Auth = () => Promise<ContentStudioAuthConfig>;

export function fetchAiChoices(siteRootKey: string, auth: Auth, signal?: AbortSignal): Promise<AiChoices> {
  return contentStudioGet<AiChoices>(
    `${CONTENT_STUDIO_AI_MODELS_PATH}?siteRootKey=${encodeURIComponent(siteRootKey)}`,
    auth,
    signal,
  );
}

export function saveAiDefaults(
  body: { siteRootKey: string; tasks: Record<AiTask, AiModelChoice[]>; expectedRevision: number },
  auth: Auth,
  signal?: AbortSignal,
): Promise<AiChoices> {
  return send<AiChoices>("", body, auth, signal);
}

export function fetchAiConnectors(auth: Auth, signal?: AbortSignal): Promise<AiConnector[]> {
  return contentStudioGet<AiConnector[]>(`${CONTENT_STUDIO_AI_MODELS_PATH}/connectors`, auth, signal);
}

export function setAiConnectorEnabled(providerId: string, enabled: boolean, auth: Auth): Promise<AiConnector[]> {
  return send<AiConnector[]>(`/connectors/${encodeURIComponent(providerId)}?enabled=${enabled}`, undefined, auth);
}

async function send<T>(path: string, body: object | undefined, auth: Auth, signal?: AbortSignal): Promise<T> {
  const result = await contentStudioSendJson<T>(`${CONTENT_STUDIO_AI_MODELS_PATH}${path}`, "PUT", auth, body, signal);
  if (!result) throw new Error("The server returned an empty response.");
  return result;
}
