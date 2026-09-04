import type { WhereUsedItemDto } from "./where-used.api.js";

export type SafeDeleteDecision =
  | "safe"
  | "warning"
  | "requiresConfirmation"
  | "blocked"
  | "indeterminate";

export interface SafeDeleteTargetDto {
  targetKey: string;
  targetKind: "content" | "media";
  decision: SafeDeleteDecision;
  reason: string;
  fingerprint: string;
  targetDisplayName?: string | null;
  visibleDependencyTotal: number;
  hasRestrictedDependencies: boolean;
  visibleItems: WhereUsedItemDto[];
}

export interface SafeDeleteBulkDto {
  targets: SafeDeleteTargetDto[];
  anyBlocked: boolean;
  anyRequiresConfirmation: boolean;
  allSafeOrWarning: boolean;
}

export interface SafeDeleteConfirmDto {
  confirmed: boolean;
  fingerprint: string;
}

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

async function authorizedFetch(
  getConfig: () => Promise<AuthConfig>,
  path: string,
  init: RequestInit,
): Promise<Response> {
  const config = await getConfig();
  const base = config.base ?? "";
  const token = (await config.token()) ?? "";
  return fetch(`${base}${path}`, {
    ...init,
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "application/json",
      "Content-Type": "application/json",
      Authorization: `Bearer ${token}`,
      ...(init.headers ?? {}),
    },
  });
}

export async function evaluateSafeDelete(
  getConfig: () => Promise<AuthConfig>,
  targets: Array<{ targetKey: string; targetKind: "content" | "media" }>,
  signal?: AbortSignal,
): Promise<SafeDeleteBulkDto> {
  const response = await authorizedFetch(
    getConfig,
    "/umbraco/management/api/v1/umbfy/content-guard/safe-delete/evaluate",
    {
      method: "POST",
      body: JSON.stringify({ targets }),
      signal,
    },
  );

  if (!response.ok) {
    const error = new Error(`Safe Delete evaluate failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }

  return (await response.json()) as SafeDeleteBulkDto;
}

export async function confirmSafeDelete(
  getConfig: () => Promise<AuthConfig>,
  target: { targetKey: string; targetKind: "content" | "media"; fingerprint: string },
  signal?: AbortSignal,
): Promise<SafeDeleteConfirmDto> {
  const response = await authorizedFetch(
    getConfig,
    "/umbraco/management/api/v1/umbfy/content-guard/safe-delete/confirm",
    {
      method: "POST",
      body: JSON.stringify(target),
      signal,
    },
  );

  if (!response.ok && response.status !== 409) {
    const error = new Error(`Safe Delete confirm failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }

  return (await response.json()) as SafeDeleteConfirmDto;
}

export function resolveTargetKind(entityType: string | undefined): "content" | "media" {
  return entityType === "media" ? "media" : "content";
}
