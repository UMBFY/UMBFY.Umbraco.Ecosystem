export type RecoveryAssessmentSummaryDto = {
  appliedCount: number;
  unappliedCount: number;
  subsequentCount: number;
  conflictCount: number;
  blockingCount: number;
  warningCount: number;
  recommendedStepCount: number;
};

export type RecoveryFindingDto = {
  code: string;
  severity: string;
  kind?: string | null;
  identity?: string | null;
  expected?: string | null;
  observed?: string | null;
  fieldPath?: string | null;
  message: string;
};

export type RecoveryRecommendedOperationDto = {
  operation: string;
  kind: string;
  identity: string;
  displayName: string;
  stableKey: string;
  blockedReason?: string | null;
};

export type RecoveryAssessmentDto = {
  id: string;
  deploymentId: string;
  deploymentFingerprint: string;
  planId: string;
  planFingerprint: string;
  status: string;
  mode: string;
  actor: string;
  startedUtc: string;
  completedUtc: string;
  fingerprint: string;
  failureMessage?: string | null;
  summary: RecoveryAssessmentSummaryDto;
  findings?: RecoveryFindingDto[] | null;
  recommendedOperations?: RecoveryRecommendedOperationDto[] | null;
};

export type RecoveryPlanStepDto = {
  id: string;
  sequence: number;
  operation: string;
  kind: string;
  identity: string;
  displayName: string;
  stableKey: string;
  fingerprint: string;
  blockedReason?: string | null;
};

export type RecoveryPlanDto = {
  id: string;
  assessmentId: string;
  deploymentId: string;
  targetEnvironmentId: string;
  status: string;
  mode: string;
  createdBy: string;
  createdUtc: string;
  fingerprint: string;
  destructive: boolean;
  riskLevel: string;
  stepCount: number;
  steps?: RecoveryPlanStepDto[] | null;
  findings?: RecoveryFindingDto[] | null;
};

export type RecoveryApprovalDto = {
  id: string;
  recoveryPlanId: string;
  recoveryPlanFingerprint: string;
  status: string;
  requestedBy: string;
  requestedUtc: string;
  decidedBy?: string | null;
  decidedUtc?: string | null;
  comment?: string | null;
  destructiveAcknowledged: boolean;
  criticalAcknowledged: boolean;
  fingerprint: string;
};

export type RecoveryExecutionStepDto = {
  id: string;
  sequence: number;
  operation: string;
  kind: string;
  identity: string;
  displayName: string;
  status: string;
  planStepFingerprint: string;
  failureMessage?: string | null;
  message?: string | null;
};

export type RecoveryExecutionDto = {
  id: string;
  recoveryPlanId: string;
  recoveryPlanFingerprint: string;
  deploymentId: string;
  assessmentId: string;
  targetEnvironmentId: string;
  status: string;
  startedBy: string;
  startedUtc: string;
  completedUtc?: string | null;
  executionFingerprint: string;
  failureCode?: string | null;
  failureMessage?: string | null;
  succeededSteps: number;
  failedSteps: number;
  observedPostSnapshotId?: string | null;
  verificationId?: string | null;
  steps?: RecoveryExecutionStepDto[] | null;
};

export type ApproveRecoveryBody = {
  destructiveAcknowledged: boolean;
  criticalAcknowledged: boolean;
  comment?: string;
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

export async function assessRecovery(
  getConfig: () => Promise<OpenApiConfig>,
  deploymentId: string,
  signal?: AbortSignal,
): Promise<RecoveryAssessmentDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/deployments/${deploymentId}/recovery/assess`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify({}),
    signal,
  });
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Assess recovery failed (${response.status}): ${body}`);
  }
  return (await response.json()) as RecoveryAssessmentDto;
}

export async function listAssessments(
  getConfig: () => Promise<OpenApiConfig>,
  deploymentId: string,
  signal?: AbortSignal,
): Promise<RecoveryAssessmentDto[]> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/deployments/${deploymentId}/recovery/assessments`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`List recovery assessments failed (${response.status})`);
  }
  return (await response.json()) as RecoveryAssessmentDto[];
}

export async function createRecoveryPlan(
  getConfig: () => Promise<OpenApiConfig>,
  assessmentId: string,
  signal?: AbortSignal,
): Promise<RecoveryPlanDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/recovery/assessments/${assessmentId}/plans`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify({}),
    signal,
  });
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Create recovery plan failed (${response.status}): ${body}`);
  }
  return (await response.json()) as RecoveryPlanDto;
}

export async function getRecoveryPlan(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  signal?: AbortSignal,
): Promise<RecoveryPlanDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/recovery/plans/${planId}`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`Fetch recovery plan failed (${response.status})`);
  }
  return (await response.json()) as RecoveryPlanDto;
}

export async function requestRecoveryApproval(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  signal?: AbortSignal,
): Promise<RecoveryApprovalDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/recovery/plans/${planId}/approval-requests`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Request recovery approval failed (${response.status}): ${body}`);
  }
  return (await response.json()) as RecoveryApprovalDto;
}

export async function approveRecovery(
  getConfig: () => Promise<OpenApiConfig>,
  approvalId: string,
  body: ApproveRecoveryBody,
  signal?: AbortSignal,
): Promise<RecoveryApprovalDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/recovery/approvals/${approvalId}/approve`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify(body),
    signal,
  });
  if (!response.ok) {
    const text = await response.text();
    throw new Error(`Approve recovery failed (${response.status}): ${text}`);
  }
  return (await response.json()) as RecoveryApprovalDto;
}

export async function rejectRecovery(
  getConfig: () => Promise<OpenApiConfig>,
  approvalId: string,
  reason: string,
  signal?: AbortSignal,
): Promise<RecoveryApprovalDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/recovery/approvals/${approvalId}/reject`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify({ comment: reason }),
    signal,
  });
  if (!response.ok) {
    const text = await response.text();
    throw new Error(`Reject recovery failed (${response.status}): ${text}`);
  }
  return (await response.json()) as RecoveryApprovalDto;
}

export async function executeRecovery(
  getConfig: () => Promise<OpenApiConfig>,
  planId: string,
  productionConfirmed = false,
  signal?: AbortSignal,
): Promise<RecoveryExecutionDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/recovery/plans/${planId}/execute`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify({ productionConfirmed }),
    signal,
  });
  if (!response.ok) {
    const text = await response.text();
    throw new Error(`Execute recovery failed (${response.status}): ${text}`);
  }
  return (await response.json()) as RecoveryExecutionDto;
}

export async function getRecoveryExecution(
  getConfig: () => Promise<OpenApiConfig>,
  id: string,
  signal?: AbortSignal,
): Promise<RecoveryExecutionDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/recovery/executions/${id}`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`Fetch recovery execution failed (${response.status})`);
  }
  return (await response.json()) as RecoveryExecutionDto;
}

export async function listRecoveryExecutions(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<RecoveryExecutionDto[]> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/recovery/executions`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`List recovery executions failed (${response.status})`);
  }
  return (await response.json()) as RecoveryExecutionDto[];
}
