export type DeploymentDto = {
  id: string;
  planId: string;
  planFingerprint: string;
  approvalRequestId?: string | null;
  sourceEnvironmentId: string;
  targetEnvironmentId: string;
  status: string;
  /** Server-decided: work may still be happening on the target. */
  isActive: boolean;
  startedBy: string;
  startedUtc: string;
  completedUtc?: string | null;
  schemaVersion: string;
  policyVersion: string;
  deploymentFingerprint: string;
  failureCode?: string | null;
  failureMessage?: string | null;
  succeededSteps: number;
  failedSteps: number;
  totalSteps: number;
  cancellationRequested: boolean;
  steps: DeploymentStepDto[];
};

export type DeploymentStepDto = {
  id: string;
  sequence: number;
  operation: string;
  kind: string;
  identity: string;
  displayName: string;
  status: string;
  planStepFingerprint: string;
  failureCode?: string | null;
  failureMessage?: string | null;
  message?: string | null;
};

export type DeploymentEventDto = {
  id: string;
  kind: string;
  actor: string;
  occurredUtc: string;
  stepSequence?: number | null;
  failureCode?: string | null;
  reason?: string | null;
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

export async function executePlan(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  productionConfirmed = false,
  signal?: AbortSignal,
): Promise<DeploymentDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/plans/${planId}/execute`,
    {
      method: "POST",
      headers: await authHeaders(getConfig),
      body: JSON.stringify({ productionConfirmed }),
      signal,
    },
  );
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Execute failed (${response.status}): ${body}`);
  }
  return (await response.json()) as DeploymentDto;
}

export type ListDeploymentsQuery = {
  sourceEnvironmentId?: string;
  targetEnvironmentId?: string;
  planId?: string;
  status?: string;
  /** true = only deployments still in flight; false = only terminal ones; omitted = both. */
  activeOnly?: boolean;
  skip?: number;
  take?: number;
};

/** A page of deployment history, with the total matching the same filters. */
export type DeploymentPageDto = {
  items: DeploymentDto[];
  total: number;
  skip: number;
  take: number;
};

/**
 * Lists one page of deployment history and the total that matches the filters,
 * so the UI can page the whole history rather than show a silent first page.
 *
 * Tolerates a server that still returns a bare array (a client newer than its
 * host): the page is then the array, with the total inferred from it.
 */
export async function listDeploymentsPage(
  getConfig: () => Promise<OpenApiConfig>,
  query: ListDeploymentsQuery = {},
  signal?: AbortSignal,
): Promise<DeploymentPageDto> {
  const base = await baseUrl(getConfig);
  const params = new URLSearchParams();
  if (query.sourceEnvironmentId) params.set("sourceEnvironmentId", query.sourceEnvironmentId);
  if (query.targetEnvironmentId) params.set("targetEnvironmentId", query.targetEnvironmentId);
  if (query.planId) params.set("planId", query.planId);
  if (query.status) params.set("status", query.status);
  if (query.activeOnly !== undefined) params.set("activeOnly", String(query.activeOnly));
  if (query.skip !== undefined) params.set("skip", String(query.skip));
  if (query.take !== undefined) params.set("take", String(query.take));
  const qs = params.toString();
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/deployments${qs ? `?${qs}` : ""}`,
    { headers: await authHeaders(getConfig), signal },
  );
  if (!response.ok) {
    throw new Error(`List deployments failed (${response.status})`);
  }

  const payload = (await response.json()) as DeploymentPageDto | DeploymentDto[] | null;
  const skip = query.skip ?? 0;
  const take = query.take ?? 50;

  if (Array.isArray(payload)) {
    return { items: payload, total: skip + payload.length, skip, take };
  }

  const items = Array.isArray(payload?.items) ? payload.items : [];
  return {
    items,
    total: typeof payload?.total === "number" ? payload.total : skip + items.length,
    skip: typeof payload?.skip === "number" ? payload.skip : skip,
    take: typeof payload?.take === "number" ? payload.take : take,
  };
}

/** Items only, for the "recent activity" widgets that show a fixed few. */
export async function listDeployments(
  getConfig: () => Promise<OpenApiConfig>,
  query: ListDeploymentsQuery = {},
  signal?: AbortSignal,
): Promise<DeploymentDto[]> {
  return (await listDeploymentsPage(getConfig, query, signal)).items;
}

export async function getDeployment(
  getConfig: () => Promise<OpenApiConfig>,
  deploymentId: string,
  signal?: AbortSignal,
): Promise<DeploymentDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/deployments/${deploymentId}`,
    { headers: await authHeaders(getConfig), signal },
  );
  if (!response.ok) {
    throw new Error(`Fetch deployment failed (${response.status})`);
  }
  return (await response.json()) as DeploymentDto;
}

export async function cancelDeployment(
  getConfig: () => Promise<OpenApiConfig>,
  deploymentId: string,
  signal?: AbortSignal,
): Promise<DeploymentDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/deployments/${deploymentId}/cancel`,
    { method: "POST", headers: await authHeaders(getConfig), signal },
  );
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Cancel failed (${response.status}): ${body}`);
  }
  return (await response.json()) as DeploymentDto;
}
