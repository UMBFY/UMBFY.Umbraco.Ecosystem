export type ContentGuardIndexStatusCode =
  | "healthy"
  | "rebuilding"
  | "failed"
  | "rebuildRequired";

export interface ContentGuardIndexStatusDto {
  status: ContentGuardIndexStatusCode | string;
  isRebuilding: boolean;
  isHealthy: boolean;
  rebuildRequired: boolean;
  edgeCount: number;
  sourceCount: number;
  lastSuccessfulIndexUtc?: string | null;
  lastRebuildCompletedUtc?: string | null;
  lastErrorSummary?: string | null;
  schemaVersion: string;
  canRebuild: boolean;
  license?: {
    state: string;
    isUsable: boolean;
    reason?: string | null;
    validUntil?: string | null;
    lastValidatedUtc?: string | null;
    planName?: string | null;
    manageSubscriptionUrl?: string | null;
  } | null;
}

export interface ContentGuardIndexRebuildResponseDto {
  acceptance: "accepted" | "alreadyRunning" | string;
  index: ContentGuardIndexStatusDto;
}

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

async function authHeaders(getConfig: () => Promise<AuthConfig>): Promise<{
  base: string;
  headers: Record<string, string>;
  credentials: RequestCredentials;
}> {
  const config = await getConfig();
  const token = (await config.token()) ?? "";
  return {
    base: config.base ?? "",
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "application/json",
      Authorization: `Bearer ${token}`,
    },
  };
}

export async function fetchContentGuardIndexStatus(
  getConfig: () => Promise<AuthConfig>,
  signal?: AbortSignal,
): Promise<ContentGuardIndexStatusDto> {
  const { base, headers, credentials } = await authHeaders(getConfig);
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/content-guard/index`, {
    method: "GET",
    credentials,
    headers,
    signal,
  });
  if (!response.ok) {
    const error = new Error(`Index status request failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }
  return (await response.json()) as ContentGuardIndexStatusDto;
}

export async function requestContentGuardIndexRebuild(
  getConfig: () => Promise<AuthConfig>,
  signal?: AbortSignal,
): Promise<ContentGuardIndexRebuildResponseDto> {
  const { base, headers, credentials } = await authHeaders(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1/umbfy/content-guard/index/rebuild`,
    {
      method: "POST",
      credentials,
      headers: {
        ...headers,
        "Content-Type": "application/json",
      },
      signal,
    },
  );
  if (!response.ok) {
    const error = new Error(`Index rebuild request failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }
  return (await response.json()) as ContentGuardIndexRebuildResponseDto;
}
