/**
 * Minimal authenticated fetch for this package's Management API endpoints.
 *
 * Written locally rather than taken from a shared library because Property Rules has no
 * dependency on any other UMBFY package (ADR-0019 D1), and deliberately does not reach for
 * a generated OpenAPI client so the package ships no extra runtime.
 */

import { UMBFY_PROPERTY_RULES_API_PREFIX } from "../constants.js";

/** The subset of Umbraco's OpenAPI configuration these calls need. */
export interface UmbfyApiConfiguration {
  readonly base?: string;
  readonly credentials?: RequestCredentials;
  readonly token?: () => Promise<string | undefined> | string | undefined;
}

/** Supplies a fresh configuration per call, so a refreshed token is picked up. */
export type UmbfyApiConfigurationProvider = () => Promise<UmbfyApiConfiguration> | UmbfyApiConfiguration;

/** An HTTP failure. Carries the status only: a response body may contain content values. */
export class UmbfyPropertyRulesApiError extends Error {
  constructor(readonly status: number) {
    super(`The Property Rules API request failed with status ${status}.`);
    this.name = "UmbfyPropertyRulesApiError";
  }
}

const API_ROOT = "/umbraco/management/api/v1/";

function buildUrl(base: string | undefined, path: string, query?: Record<string, string | undefined>): string {
  const root = `${(base ?? "").replace(/\/+$/, "")}${API_ROOT}${UMBFY_PROPERTY_RULES_API_PREFIX}/`;
  const url = `${root}${path.replace(/^\/+/, "")}`;

  if (query === undefined) {
    return url;
  }

  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(query)) {
    if (value !== undefined) {
      search.set(key, value);
    }
  }

  const serialized = search.toString();
  return serialized === "" ? url : `${url}?${serialized}`;
}

/** Options for one request. */
export interface UmbfyRequestOptions {
  readonly method?: "GET" | "POST" | "PUT" | "DELETE";
  readonly query?: Record<string, string | undefined>;
  readonly body?: unknown;
  readonly signal?: AbortSignal;
}

/**
 * Performs one request and parses the JSON response.
 *
 * A non-2xx response throws {@link UmbfyPropertyRulesApiError} carrying the status alone.
 * The body is never read on failure: an error from a content endpoint could echo editorial
 * values, and nothing in this package logs those.
 */
export async function requestJson<TResponse>(
  configuration: UmbfyApiConfigurationProvider,
  path: string,
  options: UmbfyRequestOptions = {},
): Promise<TResponse> {
  const config = await configuration();
  const token = typeof config.token === "function" ? await config.token() : config.token;

  const headers: Record<string, string> = { Accept: "application/json" };
  if (token !== undefined && token !== "") {
    headers.Authorization = `Bearer ${token}`;
  }
  if (options.body !== undefined) {
    headers["Content-Type"] = "application/json";
  }

  const response = await fetch(buildUrl(config.base, path, options.query), {
    method: options.method ?? "GET",
    credentials: config.credentials,
    headers,
    body: options.body === undefined ? undefined : JSON.stringify(options.body),
    signal: options.signal,
  });

  if (!response.ok) {
    throw new UmbfyPropertyRulesApiError(response.status);
  }

  if (response.status === 204) {
    return undefined as TResponse;
  }

  return (await response.json()) as TResponse;
}
