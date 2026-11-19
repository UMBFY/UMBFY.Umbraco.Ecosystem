export type OpenApiConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

export type GetConfig = () => Promise<OpenApiConfig>;

/** Management API root for every Environment Manager endpoint. */
export const API_ROOT = "/umbraco/management/api/v1.0/umbfy/environment-manager";

/** Problem payload returned by the package's controllers for rejected writes. */
export type ApiProblem = {
  errorCode?: string;
  message?: string;
};

/** An API rejection that still carries the server's actionable message. */
export class EnvironmentManagerApiError extends Error {
  constructor(
    readonly status: number,
    readonly errorCode: string | undefined,
    message: string,
  ) {
    super(message);
    this.name = "EnvironmentManagerApiError";
  }
}

/**
 * Shared JSON request helper. Surfaces the server's `errorCode`/`message` instead of
 * a bare status code, because every rejection in this package is written to be acted on.
 */
export async function requestJson<T>(
  getConfig: GetConfig,
  path: string,
  init?: RequestInit,
  signal?: AbortSignal,
): Promise<T> {
  const config = await getConfig();
  const base = config.base ?? "";
  const token = (await config.token()) ?? "";
  const headers = new Headers(init?.headers);
  headers.set("Accept", "application/json");
  headers.set("Authorization", `Bearer ${token}`);
  if (init?.body && !headers.has("Content-Type")) {
    headers.set("Content-Type", "application/json");
  }

  const response = await fetch(`${base}${path}`, {
    ...init,
    credentials: config.credentials ?? "include",
    headers,
    signal,
  });

  if (!response.ok) {
    throw new EnvironmentManagerApiError(
      response.status,
      ...(await readProblem(response, path)),
    );
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

async function readProblem(
  response: Response,
  path: string,
): Promise<[string | undefined, string]> {
  let body: unknown;
  try {
    body = await response.json();
  } catch {
    body = undefined;
  }

  const problem = (body ?? {}) as ApiProblem & { title?: string; detail?: string };
  const message =
    problem.message ??
    problem.detail ??
    problem.title ??
    fallbackMessage(response.status, path);

  return [problem.errorCode, message];
}

function fallbackMessage(status: number, path: string): string {
  switch (status) {
    case 401:
      return "Your backoffice session has expired. Sign in again and retry.";
    case 403:
      return "This action requires a backoffice administrator.";
    case 404:
      return `Not found: ${path}`;
    default:
      return `Request failed (${status}).`;
  }
}
