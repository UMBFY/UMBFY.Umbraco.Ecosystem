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
      if (body?.message) {
        detail = body.message;
      }
    } catch {
      /* ignore */
    }
    throw new Error(detail);
  }

  return (await response.json()) as T;
}

const apiRoot = "/umbraco/management/api/v1.0/umbfy/environment-manager";

export type ComparisonKindSummaryDto = {
  total: number;
  unchanged: number;
  added: number;
  modified: number;
  removed: number;
  conflict: number;
  unknown: number;
};

export type ComparisonSummaryDto = {
  id: string;
  sourceEnvironmentId: string;
  targetEnvironmentId: string;
  sourceSnapshotId: string;
  targetSnapshotId: string;
  createdUtc: string;
  comparisonSchemaVersion: string;
  comparisonFingerprint: string;
  sourceSnapshotCapturedUtc: string;
  targetSnapshotCapturedUtc: string;
  sourceSnapshotFingerprint: string;
  targetSnapshotFingerprint: string;
  total: number;
  unchanged: number;
  added: number;
  modified: number;
  removed: number;
  conflict: number;
  unknown: number;
  byKind: Record<string, ComparisonKindSummaryDto>;
};

export type FieldDifferenceDto = {
  path: string;
  changeType: string;
  sourceValue?: string | null;
  targetValue?: string | null;
};

export type DifferenceConflictDto = {
  code: string;
  message: string;
  candidateIdentities: string[];
};

export type ComparisonDifferenceDto = {
  kind: string;
  state: string;
  matchConfidence: string;
  stableKey: string;
  name: string;
  sourceIdentity?: string | null;
  targetIdentity?: string | null;
  logicalIdentity?: string | null;
  sourceFingerprint?: string | null;
  targetFingerprint?: string | null;
  summary?: string | null;
  unknownReasonCode?: string | null;
  fieldDifferences: FieldDifferenceDto[];
  conflict?: DifferenceConflictDto | null;
};

export type ComparisonDetailDto = {
  comparison: ComparisonSummaryDto;
  differences: ComparisonDifferenceDto[];
  totalFiltered: number;
  skip: number;
  take: number;
};

export function createComparison(
  getConfig: () => Promise<OpenApiConfig>,
  body: {
    sourceEnvironmentId: string;
    targetEnvironmentId: string;
    sourceSnapshotId?: string;
    targetSnapshotId?: string;
    useLatestSuccessfulSnapshots?: boolean;
  },
  signal?: AbortSignal,
): Promise<ComparisonSummaryDto> {
  return requestJson<ComparisonSummaryDto>(
    getConfig,
    `${apiRoot}/comparisons`,
    { method: "POST", body: JSON.stringify(body) },
    signal,
  );
}

export function fetchComparisonDetail(
  getConfig: () => Promise<OpenApiConfig>,
  comparisonId: string,
  query?: { state?: string; kind?: string; search?: string; skip?: number; take?: number },
  signal?: AbortSignal,
): Promise<ComparisonDetailDto> {
  const params = new URLSearchParams();
  if (query?.state) params.set("state", query.state);
  if (query?.kind) params.set("kind", query.kind);
  if (query?.search) params.set("search", query.search);
  if (query?.skip != null) params.set("skip", String(query.skip));
  if (query?.take != null) params.set("take", String(query.take));
  const qs = params.toString();
  return requestJson<ComparisonDetailDto>(
    getConfig,
    `${apiRoot}/comparisons/${comparisonId}${qs ? `?${qs}` : ""}`,
    undefined,
    signal,
  );
}

export function formatRelativeUtc(iso: string, now = Date.now()): string {
  const captured = new Date(iso).getTime();
  if (Number.isNaN(captured)) {
    return iso;
  }
  const deltaSec = Math.max(0, Math.round((now - captured) / 1000));
  if (deltaSec < 60) return `${deltaSec}s ago`;
  const mins = Math.round(deltaSec / 60);
  if (mins < 60) return `${mins} min ago`;
  const hours = Math.round(mins / 60);
  if (hours < 48) return `${hours} hour${hours === 1 ? "" : "s"} ago`;
  const days = Math.round(hours / 24);
  return `${days} day${days === 1 ? "" : "s"} ago`;
}
