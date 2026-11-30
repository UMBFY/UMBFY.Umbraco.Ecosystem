import { CONTENT_STUDIO_STATUS_PATH } from "../constants.js";

export interface ContentStudioStatus {
  packageId: string;
  name: string;
  version: string;
}

export interface ContentStudioAuthConfig {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
}

export type ContentStudioStatusErrorKind = "unauthorized" | "forbidden" | "failed";

export class ContentStudioRequestError extends Error {
  readonly status: number;

  constructor(status: number) {
    super(`Content Studio status request failed (${status})`);
    this.name = "ContentStudioRequestError";
    this.status = status;
  }
}

/** Maps a failed request to the message the dashboard shows; access refusals are not reported as faults. */
export function statusErrorKind(error: unknown): ContentStudioStatusErrorKind {
  if (error instanceof ContentStudioRequestError) {
    if (error.status === 401) return "unauthorized";
    if (error.status === 403) return "forbidden";
  }
  return "failed";
}

export async function fetchContentStudioStatus(
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<ContentStudioStatus> {
  const config = await getConfig();
  const headers: Record<string, string> = { Accept: "application/json" };
  const token = await config.token();
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  const response = await fetchImpl(`${config.base ?? ""}${CONTENT_STUDIO_STATUS_PATH}`, {
    method: "GET",
    credentials: config.credentials ?? "include",
    headers,
    signal,
  });

  if (!response.ok) {
    throw new ContentStudioRequestError(response.status);
  }

  return (await response.json()) as ContentStudioStatus;
}
