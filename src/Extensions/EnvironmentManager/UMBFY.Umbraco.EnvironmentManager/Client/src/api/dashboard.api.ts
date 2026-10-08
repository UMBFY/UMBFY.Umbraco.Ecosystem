export type DashboardEnvironmentItemDto = {
  id: string;
  name: string;
  environmentType: string;
  connectionStatus: string;
  verifiedRemoteIdentity?: string | null;
  lastCheckedUtc?: string | null;
  lastSnapshotUtc?: string | null;
};

export type DashboardSummaryDto = {
  environments: {
    total: number;
    connected: number;
    healthy: number;
    items: DashboardEnvironmentItemDto[];
  };
  deployments: {
    active: number;
    succeeded: number;
    failed: number;
    partiallyApplied: number;
    recoveryRequired: number;
    verificationMismatch: number;
    recent: Array<{
      id: string;
      planId: string;
      sourceEnvironmentId: string;
      targetEnvironmentId: string;
      status: string;
      startedUtc: string;
      completedUtc?: string | null;
    }>;
  };
  approvals: {
    pending: number;
    highRisk: number;
    stale: number;
  };
  drift: {
    environmentsWithActiveFindings: number;
  };
  recentActivity: Array<{
    kind: string;
    summary: string;
    occurredUtc: string;
    relatedId?: string | null;
    environmentId?: string | null;
  }>;
  setupIncomplete: boolean;
  cluster?: {
    logicalEnvironmentIdentity: string;
    clusterMode: string;
    topologyConfidence: string;
    hostingProvider: string;
    nodeCount: number;
    healthyNodes: number;
    unhealthyNodes: number;
    promotionReadiness: string;
    convergence: string;
    schedulingPublisherNodeIdentity?: string | null;
    activeCoordinatorNodeIdentity?: string | null;
    activeFenceToken?: number | null;
    nodes: Array<{
      nodeIdentity: string;
      role: string;
      healthStatus: string;
      umbracoVersion?: string | null;
      packageVersion?: string | null;
      lastHeartbeatUtc: string;
      observationKind: string;
    }>;
    warnings: string[];
  } | null;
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

export async function fetchDashboard(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<DashboardSummaryDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/dashboard`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`Fetch dashboard failed (${response.status})`);
  }
  return (await response.json()) as DashboardSummaryDto;
}

/** Topology order: Local → Development → Testing → Staging → Production → Custom/other. */
export function topologyOrder(environmentType: string): number {
  switch (environmentType?.toLowerCase()) {
    case "local":
      return 0;
    case "development":
      return 1;
    case "testing":
      return 2;
    case "staging":
      return 3;
    case "production":
      return 4;
    default:
      return 5;
  }
}

export function sortTopology(items: DashboardEnvironmentItemDto[]): DashboardEnvironmentItemDto[] {
  return [...items].sort((a, b) => {
    const order = topologyOrder(a.environmentType) - topologyOrder(b.environmentType);
    return order !== 0 ? order : a.name.localeCompare(b.name);
  });
}
