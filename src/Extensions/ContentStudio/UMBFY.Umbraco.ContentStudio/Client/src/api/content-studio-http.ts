export interface ContentStudioAuthConfig {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
}

export type ContentStudioRequestErrorKind = "unauthorized" | "forbidden" | "failed";

export class ContentStudioRequestError extends Error {
  readonly status: number;
  /** Raw response body text when available. */
  readonly body?: string;
  /** Best-effort human message extracted from the response for validation UI. */
  readonly validationMessage?: string;

  constructor(status: number, path: string, body?: string, validationMessage?: string) {
    super(`Content Studio request failed (${status}) for ${path}`);
    this.name = "ContentStudioRequestError";
    this.status = status;
    this.body = body;
    this.validationMessage = validationMessage;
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

/**
 * Formats a Content Studio / ASP.NET validation response for UI display.
 * Handles plain text, JSON strings, and ProblemDetails-style payloads.
 */
export function formatContentStudioValidationError(
  error: unknown,
  fallback = "Request validation failed.",
): string {
  if (error instanceof ContentStudioRequestError) {
    if (error.validationMessage?.trim()) return error.validationMessage.trim();
    if (error.body?.trim()) {
      const parsed = parseValidationBody(error.body);
      if (parsed) return parsed;
      return error.body.trim();
    }
  }
  if (error instanceof Error && error.message.trim()) return error.message.trim();
  return fallback;
}

function parseValidationBody(body: string): string | undefined {
  const trimmed = body.trim();
  if (!trimmed) return undefined;

  try {
    const parsed: unknown = JSON.parse(trimmed);
    if (typeof parsed === "string" && parsed.trim()) return parsed.trim();
    if (parsed && typeof parsed === "object") {
      const obj = parsed as Record<string, unknown>;
      const parts: string[] = [];

      if (typeof obj.title === "string" && obj.title.trim()) parts.push(obj.title.trim());
      if (typeof obj.detail === "string" && obj.detail.trim()) parts.push(obj.detail.trim());
      if (typeof obj.message === "string" && obj.message.trim()) parts.push(obj.message.trim());

      if (obj.errors && typeof obj.errors === "object") {
        for (const [field, value] of Object.entries(obj.errors as Record<string, unknown>)) {
          if (Array.isArray(value)) {
            for (const item of value) {
              if (typeof item === "string" && item.trim()) {
                parts.push(field === "" ? item.trim() : `${field}: ${item.trim()}`);
              }
            }
          } else if (typeof value === "string" && value.trim()) {
            parts.push(field === "" ? value.trim() : `${field}: ${value.trim()}`);
          }
        }
      }

      if (parts.length) return [...new Set(parts)].join("\n");
    }
  } catch {
    // Not JSON — treat as plain text below.
  }

  // Strip surrounding quotes from ASP.NET BadRequest(string) JSON text bodies.
  if (
    (trimmed.startsWith('"') && trimmed.endsWith('"')) ||
    (trimmed.startsWith("'") && trimmed.endsWith("'"))
  ) {
    try {
      const unquoted = JSON.parse(trimmed);
      if (typeof unquoted === "string" && unquoted.trim()) return unquoted.trim();
    } catch {
      return trimmed.slice(1, -1).trim() || undefined;
    }
  }

  return trimmed;
}

async function readErrorPayload(response: Response): Promise<{ body?: string; validationMessage?: string }> {
  try {
    const body = await response.text();
    if (!body) return {};
    return { body, validationMessage: parseValidationBody(body) };
  } catch {
    return {};
  }
}

async function throwRequestError(response: Response, path: string): Promise<never> {
  const { body, validationMessage } = await readErrorPayload(response);
  throw new ContentStudioRequestError(response.status, path, body, validationMessage);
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
    await throwRequestError(response, path);
  }
  return (await response.json()) as T;
}

/** Reads a file that needs the user's sign-in, such as a picture that is not public. */
export async function contentStudioGetBlob(
  path: string,
  getConfig: () => Promise<ContentStudioAuthConfig>,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<Blob> {
  const response = await authorizedFetch(path, "GET", getConfig, signal, undefined, fetchImpl);
  if (!response.ok) {
    await throwRequestError(response, path);
  }
  return response.blob();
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
    await throwRequestError(response, path);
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
