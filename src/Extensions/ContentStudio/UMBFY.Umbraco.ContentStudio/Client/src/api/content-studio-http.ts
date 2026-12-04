export interface ContentStudioAuthConfig {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
}

export type ContentStudioRequestErrorKind = "unauthorized" | "forbidden" | "failed";

export class ContentStudioRequestError extends Error {
  readonly status: number;

  constructor(status: number, path: string) {
    super(`Content Studio request failed (${status}) for ${path}`);
    this.name = "ContentStudioRequestError";
    this.status = status;
  }
}

/** Maps a failed request to the message the UI shows; access refusals are not reported as faults. */
export function requestErrorKind(error: unknown): ContentStudioRequestErrorKind {
  if (error instanceof ContentStudioRequestError) {
    if (error.status === 401) return "unauthorized";
    if (error.status === 403) return "forbidden";
  }
  return "failed";
}

async function authorizedFetch(
  path: string,
  method: string,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  body?: unknown,
  fetchImpl: typeof fetch = fetch,
): Promise<Response> {
  const config = await getConfig();
  const headers: Record<string, string> = { Accept: "application/json" };
  if (body !== undefined) {
    headers["Content-Type"] = "application/json";
  }
  const token = await config.token();
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  return fetchImpl(`${config.base ?? ""}${path}`, {
    method,
    credentials: config.credentials ?? "include",
    headers,
    signal,
    body: body === undefined ? undefined : JSON.stringify(body),
  });
}

export async function contentStudioGet<T>(
  path: string,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<T> {
  const response = await authorizedFetch(path, "GET", getConfig, signal, undefined, fetchImpl);
  if (!response.ok) {
    throw new ContentStudioRequestError(response.status, path);
  }
  return (await response.json()) as T;
}

export async function contentStudioSendJson<T>(
  path: string,
  method: "POST" | "PUT" | "DELETE",
  getConfig: () => Promise<ContentStudioAuthConfig>,
  body?: unknown,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<T | undefined> {
  const response = await authorizedFetch(path, method, getConfig, signal, body, fetchImpl);
  if (!response.ok) {
    throw new ContentStudioRequestError(response.status, path);
  }
  if (response.status === 204) {
    return undefined;
  }
  const text = await response.text();
  if (!text) {
    return undefined;
  }
  return JSON.parse(text) as T;
}
