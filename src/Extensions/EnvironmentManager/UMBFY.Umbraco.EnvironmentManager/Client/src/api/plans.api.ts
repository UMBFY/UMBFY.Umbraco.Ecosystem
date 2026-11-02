export type PlanStepDto = {
  id: string;
  sequence: number;
  operation: string;
  kind: string;
  differenceStableKey: string;
  displayName: string;
  selectionReason: string;
  riskLevel: string;
  riskScore: number;
  destructive: boolean;
  inclusionReason?: string | null;
  dependencyStepStableKeys: string[];
  preconditions: { code: string; message: string; evidence?: string | null }[];
  postconditions: { code: string; message: string; evidence?: string | null }[];
  fingerprint: string;
};

export type PromotionPlanDto = {
  id: string;
  comparisonId: string;
  status: string;
  planningReadiness: string;
  planFingerprint: string;
  staleReason?: string | null;
  summary: {
    totalSteps: number;
    creates: number;
    updates: number;
    deletes: number;
    destructiveSteps: number;
    warnings: number;
    blockers: number;
    overallRisk: string;
    userSelected: number;
    dependencyIncluded: number;
  };
  steps: PlanStepDto[];
  warnings: { code: string; message: string; riskLevel: string; relatedItem?: string | null }[];
  blockers: { code: string; message: string; relatedItem?: string | null; evidence?: string | null }[];
};

export type PreflightDto = {
  planId: string;
  status: string;
  checkedUtc: string;
  checks: { code: string; name: string; status: string; detail: string }[];
  warnings: { code: string; message: string; riskLevel: string }[];
  blockers: { code: string; message: string }[];
};

type OpenApiConfig = { base?: string; token: () => Promise<string | undefined> };

async function authHeaders(getConfig: () => Promise<OpenApiConfig>): Promise<HeadersInit> {
  const config = await getConfig();
  const token = await config.token();
  return {
    Accept: "application/json",
    "Content-Type": "application/json",
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
  };
}

function baseUrl(getConfig: () => Promise<OpenApiConfig>): Promise<string> {
  return getConfig().then((c) => (c.base ?? "").replace(/\/$/, ""));
}

export async function createPromotionPlan(
  getConfig: () => Promise<OpenApiConfig>,
  comparisonId: string,
  mode: "all" | "selected" = "all",
  differenceIds: string[] = [],
  signal?: AbortSignal,
): Promise<PromotionPlanDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${base}/umbraco/management/api/v1.0/umbfy/environment-manager/comparisons/${comparisonId}/plans`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify({
      selection: mode === "all" ? { mode: "all" } : { mode: "selected", differenceIds },
    }),
    signal,
  });
  if (!response.ok) {
    throw new Error(`Create plan failed (${response.status})`);
  }
  return (await response.json()) as PromotionPlanDto;
}

export async function fetchPlan(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  signal?: AbortSignal,
): Promise<PromotionPlanDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${base}/umbraco/management/api/v1.0/umbfy/environment-manager/plans/${planId}`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`Fetch plan failed (${response.status})`);
  }
  return (await response.json()) as PromotionPlanDto;
}

export async function runPlanPreflight(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  signal?: AbortSignal,
): Promise<PreflightDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${base}/umbraco/management/api/v1.0/umbfy/environment-manager/plans/${planId}/preflight`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`Preflight failed (${response.status})`);
  }
  return (await response.json()) as PreflightDto;
}
