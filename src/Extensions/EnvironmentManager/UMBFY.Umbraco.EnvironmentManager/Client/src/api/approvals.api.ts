export type ApprovalRequestDto = {
  id: string;
  planId: string;
  planFingerprint: string;
  status: string;
  requestedBy: string;
  requestedUtc: string;
  policyVersion: string;
  requestFingerprint: string;
  requiredApprovals: number;
  receivedApprovals: number;
  overallRisk: string;
  destructiveSteps: number;
  criticalSteps: number;
  highSteps: number;
  selfApprovalAllowed: boolean;
  destructiveAcknowledgementRequired: boolean;
  criticalAcknowledgementRequired: boolean;
  requirementReasons: string[];
  invalidationReason?: string | null;
  decisions: {
    id: string;
    decision: string;
    actor: string;
    decidedUtc: string;
    planFingerprint: string;
    comment?: string | null;
    destructiveAcknowledged: boolean;
    criticalRiskAcknowledged: boolean;
  }[];
  events: {
    id: string;
    kind: string;
    actor: string;
    occurredUtc: string;
    reason?: string | null;
    metadata?: string | null;
  }[];
};

export type ExecutionEligibilityDto = {
  planId: string;
  planFingerprint: string;
  status: string;
  approvalRequestId?: string | null;
  reasons: string[];
  evaluatedUtc: string;
  isEligible: boolean;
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

export async function requestPlanApproval(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  signal?: AbortSignal,
): Promise<ApprovalRequestDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/plans/${planId}/approval-requests`,
    { method: "POST", headers: await authHeaders(getConfig), signal },
  );
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Request approval failed (${response.status}): ${body}`);
  }
  return (await response.json()) as ApprovalRequestDto;
}

export async function fetchPlanApproval(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  signal?: AbortSignal,
): Promise<ApprovalRequestDto | null> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/plans/${planId}/approval`,
    { headers: await authHeaders(getConfig), signal },
  );
  if (response.status === 404) return null;
  if (!response.ok) {
    throw new Error(`Fetch approval failed (${response.status})`);
  }
  return (await response.json()) as ApprovalRequestDto;
}

export async function approveApprovalRequest(
  getConfig: () => Promise<OpenApiConfig>,
  requestId: string,
  options: { comment?: string; destructiveAcknowledged?: boolean; criticalRiskAcknowledged?: boolean },
  signal?: AbortSignal,
): Promise<ApprovalRequestDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/approval-requests/${requestId}/approve`,
    {
      method: "POST",
      headers: await authHeaders(getConfig),
      body: JSON.stringify(options),
      signal,
    },
  );
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Approve failed (${response.status}): ${body}`);
  }
  return (await response.json()) as ApprovalRequestDto;
}

export async function rejectApprovalRequest(
  getConfig: () => Promise<OpenApiConfig>,
  requestId: string,
  reason: string,
  signal?: AbortSignal,
): Promise<ApprovalRequestDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/approval-requests/${requestId}/reject`,
    {
      method: "POST",
      headers: await authHeaders(getConfig),
      body: JSON.stringify({ reason }),
      signal,
    },
  );
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Reject failed (${response.status}): ${body}`);
  }
  return (await response.json()) as ApprovalRequestDto;
}

export async function fetchExecutionEligibility(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  signal?: AbortSignal,
): Promise<ExecutionEligibilityDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/plans/${planId}/execution-eligibility`,
    { headers: await authHeaders(getConfig), signal },
  );
  if (!response.ok) {
    throw new Error(`Eligibility failed (${response.status})`);
  }
  return (await response.json()) as ExecutionEligibilityDto;
}
