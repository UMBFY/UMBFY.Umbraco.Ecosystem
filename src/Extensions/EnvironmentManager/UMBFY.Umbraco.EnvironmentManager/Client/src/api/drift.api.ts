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
    let detail = `Request failed: ${response.status}`;
    try {
      const body = (await response.json()) as { message?: string };
      if (body?.message) detail = body.message;
    } catch {
      /* ignore */
    }
    throw new Error(detail);
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

const apiRoot = "/umbraco/management/api/v1.0/umbfy/environment-manager";

export type DriftSummaryDto = {
  status: string;
  active: number;
  acknowledged: number;
  resolved: number;
  info: number;
  low: number;
  medium: number;
  high: number;
  critical: number;
  lastCheckedUtc?: string | null;
  baselineSnapshotId?: string | null;
  baselineEstablishedUtc?: string | null;
};

export type BaselineDto = {
  environmentId: string;
  snapshotId: string;
  fingerprint: string;
  establishedUtc: string;
  establishedBy?: string | null;
  reason?: string | null;
  baselineLineageId: string;
};

export type DriftCheckDto = {
  id: string;
  environmentId: string;
  baselineSnapshotId?: string | null;
  currentSnapshotId?: string | null;
  comparisonId?: string | null;
  status: string;
  startedUtc: string;
  completedUtc?: string | null;
  activeFindingCount: number;
  newFindingCount: number;
  resolvedFindingCount: number;
  acknowledgedFindingCount: number;
  errorCode?: string | null;
  errorMessage?: string | null;
};

export type DriftFindingDto = {
  id: string;
  environmentId: string;
  signature: string;
  kind: string;
  differenceState: string;
  severity: string;
  status: string;
  firstDetectedUtc: string;
  lastDetectedUtc: string;
  resolvedUtc?: string | null;
  baselineSnapshotId: string;
  currentSnapshotId: string;
  logicalIdentity?: string | null;
  stableKey?: string | null;
  name: string;
  expectedFingerprint?: string | null;
  currentFingerprint?: string | null;
  fieldDifferences: Array<{ path: string; changeType: string; sourceValue?: string | null; targetValue?: string | null }>;
  reason?: string | null;
  acknowledgedBy?: string | null;
  acknowledgedUtc?: string | null;
  acknowledgementNote?: string | null;
  previousFindingId?: string | null;
  occurrence: number;
};

export type DriftEventDto = {
  id: string;
  kind: string;
  occurredUtc: string;
  findingId?: string | null;
  checkId?: string | null;
  actor?: string | null;
  detail?: string | null;
};

export function fetchDriftSummary(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<DriftSummaryDto> {
  return requestJson(getConfig, `${apiRoot}/environments/${environmentId}/drift`, undefined, signal);
}

export function fetchBaseline(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<BaselineDto | null> {
  return requestJson<BaselineDto>(getConfig, `${apiRoot}/environments/${environmentId}/baseline`, undefined, signal).catch(
    (err: Error) => {
      if (err.message.includes("404")) return null;
      throw err;
    },
  );
}

export function setBaseline(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  snapshotId: string,
  reason?: string,
  signal?: AbortSignal,
): Promise<BaselineDto> {
  return requestJson(getConfig, `${apiRoot}/environments/${environmentId}/baseline`, {
    method: "POST",
    body: JSON.stringify({ snapshotId, reason }),
  }, signal);
}

export function checkDrift(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<DriftCheckDto> {
  return requestJson(getConfig, `${apiRoot}/environments/${environmentId}/drift/check`, {
    method: "POST",
    body: JSON.stringify({ captureFreshSnapshot: true }),
  }, signal);
}

export function fetchDriftFindings(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  query?: { status?: string; severity?: string; kind?: string; search?: string },
  signal?: AbortSignal,
): Promise<{ items: DriftFindingDto[]; total: number }> {
  const params = new URLSearchParams();
  if (query?.status) params.set("status", query.status);
  if (query?.severity) params.set("severity", query.severity);
  if (query?.kind) params.set("kind", query.kind);
  if (query?.search) params.set("search", query.search);
  params.set("take", "100");
  const qs = params.toString();
  return requestJson(getConfig, `${apiRoot}/environments/${environmentId}/drift/findings${qs ? `?${qs}` : ""}`, undefined, signal);
}

export function fetchDriftEvents(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<{ items: DriftEventDto[] }> {
  return requestJson(getConfig, `${apiRoot}/environments/${environmentId}/drift/events?take=50`, undefined, signal);
}

export function acknowledgeFinding(
  getConfig: () => Promise<OpenApiConfig>,
  findingId: string,
  note?: string,
  signal?: AbortSignal,
): Promise<DriftFindingDto> {
  return requestJson(getConfig, `${apiRoot}/drift/findings/${findingId}/acknowledge`, {
    method: "POST",
    body: JSON.stringify({ note }),
  }, signal);
}
