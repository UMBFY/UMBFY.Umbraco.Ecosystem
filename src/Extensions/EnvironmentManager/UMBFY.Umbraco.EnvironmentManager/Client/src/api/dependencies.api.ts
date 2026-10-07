const API_BASE = "/umbraco/management/api/v1.0/umbfy/environment-manager";

export type DependencyEdgeDto = {
  fromStableKey: string;
  toStableKey: string;
  type: string;
  requirement: string;
  resolution: string;
  confidence: string;
  evidencePath: string;
  toDisplayName?: string | null;
  detail?: string | null;
  isDirect?: boolean | null;
  toNode?: {
    kind: string;
    stableKey: string;
    logicalIdentity?: string | null;
    displayName: string;
    fingerprint: string;
  } | null;
};

export type MissingDependencyDto = {
  requiredByStableKey: string;
  requiredByDisplayName: string;
  requiredByKind: string;
  comparisonState?: string | null;
  type: string;
  missingStableKey: string;
  missingDisplayName?: string | null;
  missingLogicalIdentity?: string | null;
  evidencePath: string;
  requirement: string;
};

export type DependencyCycleDto = {
  path: string[];
  display: string;
};

export type DependencyAnalysisDto = {
  id: string;
  snapshotId: string;
  comparisonId?: string | null;
  graphSchemaVersion: string;
  snapshotFingerprint: string;
  graphFingerprint: string;
  summary: {
    nodes: number;
    edges: number;
    resolved: number;
    missing: number;
    ambiguous: number;
    unsupported: number;
    invalid: number;
    cycles: number;
  };
  cycles: DependencyCycleDto[];
  missingDependencies: MissingDependencyDto[];
  ambiguousDependencies: DependencyEdgeDto[];
  truncated: boolean;
};

export type MissingDependencyPageDto = {
  analysis: DependencyAnalysisDto;
  items: MissingDependencyDto[];
  totalFiltered: number;
};

type AuthConfig = { base?: string; token: () => Promise<string | undefined> };

async function authHeaders(getConfig: () => Promise<AuthConfig>): Promise<HeadersInit> {
  const config = await getConfig();
  const token = await config.token();
  return {
    Accept: "application/json",
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
  };
}

export async function fetchComparisonDependencies(
  getConfig: () => Promise<AuthConfig>,
  comparisonId: string,
  signal?: AbortSignal,
): Promise<DependencyAnalysisDto> {
  const headers = await authHeaders(getConfig);
  const response = await fetch(`${API_BASE}/comparisons/${comparisonId}/dependencies`, { headers, signal });
  if (!response.ok) {
    throw new Error(`Dependency analysis failed (${response.status})`);
  }
  return (await response.json()) as DependencyAnalysisDto;
}

export async function fetchMissingDependencies(
  getConfig: () => Promise<AuthConfig>,
  comparisonId: string,
  signal?: AbortSignal,
): Promise<MissingDependencyPageDto> {
  const headers = await authHeaders(getConfig);
  const response = await fetch(`${API_BASE}/comparisons/${comparisonId}/missing-dependencies?take=100`, {
    headers,
    signal,
  });
  if (!response.ok) {
    throw new Error(`Missing dependency fetch failed (${response.status})`);
  }
  return (await response.json()) as MissingDependencyPageDto;
}
