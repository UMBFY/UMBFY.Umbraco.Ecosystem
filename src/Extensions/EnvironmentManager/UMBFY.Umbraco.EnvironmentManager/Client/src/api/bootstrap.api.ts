import type { PromotionPlanDto } from "./plans.api.js";

export type BootstrapPreviewDto = {
  sourceEnvironmentId: string;
  targetEnvironmentId: string;
  sourceSnapshotId?: string | null;
  targetSnapshotId?: string | null;
  sourceItemCountsByKind: Record<string, number>;
  targetItemCountsByKind: Record<string, number>;
  sourceManagedItemCount: number;
  targetManagedItemCount: number;
  isBootstrapCandidate: boolean;
  readiness: string;
  unsupportedRequiredOperations: string[];
  blockingReasons: string[];
  warnings: string[];
};

export type BootstrapPairBody = {
  sourceEnvironmentId: string;
  targetEnvironmentId: string;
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

const apiRoot = (base: string) => `${base}/umbraco/management/api/v1.0/umbfy/environment-manager`;

export async function previewBootstrap(
  getConfig: () => Promise<OpenApiConfig>,
  body: BootstrapPairBody,
  signal?: AbortSignal,
): Promise<BootstrapPreviewDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/bootstrap/preview`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify(body),
    signal,
  });
  if (!response.ok) {
    const text = await response.text();
    throw new Error(`Bootstrap preview failed (${response.status}): ${text}`);
  }
  return (await response.json()) as BootstrapPreviewDto;
}

export async function createBootstrapPlan(
  getConfig: () => Promise<OpenApiConfig>,
  body: BootstrapPairBody,
  signal?: AbortSignal,
): Promise<PromotionPlanDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/bootstrap/plan`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify(body),
    signal,
  });
  if (!response.ok) {
    const text = await response.text();
    throw new Error(`Create bootstrap plan failed (${response.status}): ${text}`);
  }
  return (await response.json()) as PromotionPlanDto;
}
