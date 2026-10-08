export type EnvironmentDto = {
  id: string;
  name: string;
  type: string;
  endpoint?: string | null;
  isEnabled: boolean;
  isProduction: boolean;
  createdUtc: string;
  updatedUtc: string;
  createdBy?: string | null;
  updatedBy?: string | null;
  authenticationType: string;
  credentialReference?: string | null;
  hasCredential: boolean;
  expectedRemoteIdentity?: string | null;
  verifiedRemoteIdentity?: string | null;
  connectionStatus: string;
  lastCheckedUtc?: string | null;
  lastSuccessfulConnectionUtc?: string | null;
  detectedUmbracoVersion?: string | null;
  detectedPackageVersion?: string | null;
  detectedProtocolVersion?: number | null;
  lastHealthState?: string | null;
  lastStatusDetail?: string | null;
  discoveredCapabilities: string[];
};

export type EnvironmentListDto = {
  items: EnvironmentDto[];
  total: number;
};

export type EnvironmentSafetyDto = {
  remoteMutationEnabled: boolean;
  denialReason: string;
  pipeline: string;
};

export type EnvironmentUpsertDto = {
  id?: string;
  name: string;
  type: string;
  endpoint?: string;
  isEnabled: boolean;
  authenticationType: string;
  expectedRemoteIdentity?: string;
  apiKey?: string;
};

export type ConnectionProbeDto = {
  status: string;
  detail: string;
  remoteIdentity?: string | null;
  compatibility?: string | null;
  umbracoVersion?: string | null;
  packageVersion?: string | null;
  protocolVersion?: number | null;
  healthOverall?: string | null;
  healthChecks: Array<{ key: string; state: string; description: string }>;
  capabilities: string[];
  checkedUtc: string;
};

type OpenApiConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

async function requestJson<T>(
  getConfig: () => Promise<OpenApiConfig>,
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
    throw new Error(`Request failed: ${response.status}`);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

const apiRoot = "/umbraco/management/api/v1.0/umbfy/environment-manager";

export function fetchEnvironments(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<EnvironmentListDto> {
  return requestJson<EnvironmentListDto>(getConfig, `${apiRoot}/environments`, undefined, signal);
}

export function fetchSafetyStatus(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<EnvironmentSafetyDto> {
  return requestJson<EnvironmentSafetyDto>(getConfig, `${apiRoot}/safety`, undefined, signal);
}

export function createEnvironment(
  getConfig: () => Promise<OpenApiConfig>,
  body: EnvironmentUpsertDto,
  signal?: AbortSignal,
): Promise<EnvironmentDto> {
  return requestJson<EnvironmentDto>(
    getConfig,
    `${apiRoot}/environments`,
    { method: "POST", body: JSON.stringify(body) },
    signal,
  );
}

/** Idempotent Local registration for this Umbraco instance (no remote API key). */
export function ensureLocalEnvironment(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<EnvironmentDto> {
  return requestJson<EnvironmentDto>(
    getConfig,
    `${apiRoot}/environments/ensure-local`,
    { method: "POST" },
    signal,
  );
}

export function updateEnvironment(
  getConfig: () => Promise<OpenApiConfig>,
  id: string,
  body: EnvironmentUpsertDto,
  signal?: AbortSignal,
): Promise<EnvironmentDto> {
  return requestJson<EnvironmentDto>(
    getConfig,
    `${apiRoot}/environments/${id}`,
    { method: "PUT", body: JSON.stringify(body) },
    signal,
  );
}

export function deleteEnvironment(
  getConfig: () => Promise<OpenApiConfig>,
  id: string,
  signal?: AbortSignal,
): Promise<void> {
  return requestJson<void>(
    getConfig,
    `${apiRoot}/environments/${id}`,
    { method: "DELETE" },
    signal,
  );
}

export function testConnection(
  getConfig: () => Promise<OpenApiConfig>,
  id: string,
  signal?: AbortSignal,
): Promise<ConnectionProbeDto> {
  return requestJson<ConnectionProbeDto>(
    getConfig,
    `${apiRoot}/environments/${id}/test-connection`,
    { method: "POST" },
    signal,
  );
}

export type SnapshotSummaryDto = {
  snapshotId: string;
  environmentId: string;
  capturedUtc: string;
  status: string;
  schemaVersion: string;
  stateFingerprint: string;
  itemCount: number;
  umbracoVersion?: string | null;
  packageVersion?: string | null;
  remoteEnvironmentIdentity?: string | null;
  errorCode?: string | null;
};

export type SnapshotListDto = {
  environmentId: string;
  items: SnapshotSummaryDto[];
  total: number;
  skip: number;
  take: number;
};

export type SnapshotItemDto = {
  kind: string;
  stableKey: string;
  displayName: string;
  fingerprint: string;
  parentIdentity?: string | null;
  logicalAlias?: string | null;
  canonicalData?: string | null;
};

export type SnapshotDetailDto = SnapshotSummaryDto & {
  errorMessage?: string | null;
  collectorDurationsMs: Record<string, number>;
  items: SnapshotItemDto[];
};

export function captureSnapshot(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<SnapshotDetailDto> {
  return requestJson<SnapshotDetailDto>(
    getConfig,
    `${apiRoot}/environments/${environmentId}/snapshots`,
    { method: "POST" },
    signal,
  );
}

export function fetchLatestSnapshot(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<SnapshotDetailDto> {
  return requestJson<SnapshotDetailDto>(
    getConfig,
    `${apiRoot}/environments/${environmentId}/snapshots/latest`,
    undefined,
    signal,
  );
}

export function fetchSnapshotHistory(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  skip = 0,
  take = 20,
  signal?: AbortSignal,
): Promise<SnapshotListDto> {
  return requestJson<SnapshotListDto>(
    getConfig,
    `${apiRoot}/environments/${environmentId}/snapshots?skip=${skip}&take=${take}`,
    undefined,
    signal,
  );
}

export function fetchSnapshotDetail(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  snapshotId: string,
  includeCanonicalData = false,
  signal?: AbortSignal,
): Promise<SnapshotDetailDto> {
  const query = includeCanonicalData ? "?includeCanonicalData=true" : "";
  return requestJson<SnapshotDetailDto>(
    getConfig,
    `${apiRoot}/environments/${environmentId}/snapshots/${snapshotId}${query}`,
    undefined,
    signal,
  );
}

export function abbreviateFingerprint(fingerprint: string, length = 8): string {
  if (!fingerprint) {
    return "—";
  }
  return fingerprint.length <= length ? fingerprint : `${fingerprint.slice(0, length)}…`;
}

export function describeConnectionStatus(status: string): string {
  switch (status) {
    case "Healthy":
      return "Healthy";
    case "Degraded":
      return "Degraded";
    case "Unauthorized":
      return "Unauthorized";
    case "Unavailable":
      return "Unavailable";
    case "Incompatible":
      return "Incompatible protocol";
    case "IdentityMismatch":
      return "Identity mismatch";
    case "NotConfigured":
      return "Not configured";
    case "Checking":
      return "Checking…";
    case "Disabled":
      return "Disabled";
    default:
      return status || "Unknown";
  }
}
