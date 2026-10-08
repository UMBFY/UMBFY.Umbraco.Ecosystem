export type DeploymentDto = {
  id: string;
  planId: string;
  planFingerprint: string;
  approvalRequestId?: string | null;
  sourceEnvironmentId: string;
  targetEnvironmentId: string;
  status: string;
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
  skip?: number;
  take?: number;
};

export async function listDeployments(
  getConfig: () => Promise<OpenApiConfig>,
  query: ListDeploymentsQuery = {},
  signal?: AbortSignal,
): Promise<DeploymentDto[]> {
  const base = await baseUrl(getConfig);
  const params = new URLSearchParams();
  if (query.sourceEnvironmentId) params.set("sourceEnvironmentId", query.sourceEnvironmentId);
  if (query.targetEnvironmentId) params.set("targetEnvironmentId", query.targetEnvironmentId);
  if (query.planId) params.set("planId", query.planId);
  if (query.status) params.set("status", query.status);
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
  return (await response.json()) as DeploymentDto[];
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
