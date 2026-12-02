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

export async function contentStudioGet<T>(
  path: string,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<T> {
  const config = await getConfig();
  const headers: Record<string, string> = { Accept: "application/json" };
  const token = await config.token();
  if (token) {
    headers.Authorization = `Bearer ${token}`;
  }

  const response = await fetchImpl(`${config.base ?? ""}${path}`, {
    method: "GET",
    credentials: config.credentials ?? "include",
    headers,
    signal,
  });

  if (!response.ok) {
    throw new ContentStudioRequestError(response.status, path);
  }

  return (await response.json()) as T;
}
