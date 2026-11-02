export type DashboardEnvironmentItemDto = {
  id: string;
  name: string;
  environmentType: string;
  connectionStatus: string;
  verifiedRemoteIdentity?: string | null;
  lastCheckedUtc?: string | null;
  lastSnapshotUtc?: string | null;
  detectedUmbracoVersion?: string | null;
  detectedPackageVersion?: string | null;
  isLocalInstance?: boolean;
  snapshotItemCount?: number | null;
  snapshotStatus?: string | null;
  driftBaselineConfigured?: boolean;
  driftStatus?: string | null;
  driftActiveFindings?: number;
  lastSuccessfulConnectionUtc?: string | null;
  readinessWarnings?: string[];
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
  localIdentity?: string | null;
  packageVersion?: string | null;
  umbracoVersion?: string | null;
  verifiedDeploymentsLast7Days?: number;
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

export type TopologyTemplateKind = "Local" | "Staging" | "Production";

export type TopologySlot =
  | { kind: "configured"; template: TopologyTemplateKind; environment: DashboardEnvironmentItemDto }
  | { kind: "template"; template: TopologyTemplateKind; label: string; detail: string };

/** Build Local → Staging → Production slots; templates fill gaps without fabricating healthy remotes. */
export function buildDefaultTopologySlots(items: DashboardEnvironmentItemDto[]): TopologySlot[] {
  const byType = (type: string) =>
    items.find((i) => i.environmentType.toLowerCase() === type.toLowerCase());

  const local =
    items.find((i) => i.isLocalInstance) ??
    byType("Local") ??
    items.find((i) => i.environmentType.toLowerCase() === "development");

  const staging = byType("Staging");
  const production = byType("Production");

  const slots: TopologySlot[] = [];
  if (local) {
    slots.push({ kind: "configured", template: "Local", environment: local });
  } else {
    slots.push({
      kind: "template",
      template: "Local",
      label: "Local",
      detail: "This instance — confirm to register",
    });
  }

  if (staging) {
    slots.push({ kind: "configured", template: "Staging", environment: staging });
  } else {
    slots.push({
      kind: "template",
      template: "Staging",
      label: "Staging",
      detail: "Not configured — connection required",
    });
  }

  if (production) {
    slots.push({ kind: "configured", template: "Production", environment: production });
  } else {
    slots.push({
      kind: "template",
      template: "Production",
      label: "Production",
      detail: "Not configured — connection required",
    });
  }

  return slots;
}

export function computeSystemReadiness(data: DashboardSummaryDto): {
  label: string;
  tone: "success" | "warning" | "danger" | "neutral";
} {
  if (data.deployments.recoveryRequired > 0) {
    return { label: "Recovery required", tone: "danger" };
  }
  if (data.setupIncomplete) {
    return { label: "Setup incomplete", tone: "warning" };
  }
  if (data.deployments.failed > 0 || data.deployments.verificationMismatch > 0) {
    return { label: "Attention required", tone: "warning" };
  }
  const readiness = data.cluster?.promotionReadiness ?? "";
  if (readiness && /blocked/i.test(readiness)) {
    return { label: "Cluster blocked", tone: "warning" };
  }
  const unauthorized = data.environments.items.some((i) =>
    /unauthorized/i.test(i.connectionStatus),
  );
  if (unauthorized) {
    return { label: "Authorization required", tone: "danger" };
  }
  const unknown = data.environments.items.some((i) => /unknown/i.test(i.connectionStatus));
  if (unknown) {
    return { label: "Status unknown", tone: "neutral" };
  }
  if (data.environments.total === 0) {
    return { label: "No environments", tone: "neutral" };
  }
  if (data.environments.healthy < data.environments.total) {
    return { label: "Degraded", tone: "warning" };
  }
  if (data.environments.healthy > 0) {
    return { label: "System healthy", tone: "success" };
  }
  return { label: "Status unknown", tone: "neutral" };
}
