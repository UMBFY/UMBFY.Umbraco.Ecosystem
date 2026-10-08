export type VerificationSummaryDto = {
  totalPlannedSteps: number;
  matched: number;
  mismatched: number;
  notExecuted: number;
  unverifiable: number;
  unexpectedAdded: number;
  unexpectedModified: number;
  unexpectedRemoved: number;
  dependencyIssues: number;
  driftFindings: number;
  warnings: number;
  errors: number;
};

export type StepVerificationDto = {
  deploymentStepId: string;
  planStepId: string;
  sequence: number;
  operation: string;
  kind: string;
  identity: string;
  displayName: string;
  expectedState?: string | null;
  observedState?: string | null;
  status: string;
  differences: string[];
  evidence: string[];
};

export type UnexpectedChangeDto = {
  kind: string;
  itemKind: string;
  identity: string;
  displayName: string;
  baselineFingerprint?: string | null;
  observedFingerprint?: string | null;
};

export type VerificationFindingDto = {
  code: string;
  severity: string;
  kind?: string | null;
  identity?: string | null;
  expected?: string | null;
  observed?: string | null;
  fieldPath?: string | null;
  message: string;
};

export type VerificationDto = {
  id: string;
  deploymentId: string;
  deploymentFingerprint: string;
  planId: string;
  planFingerprint: string;
  targetEnvironmentId: string;
  observedTargetSnapshotId?: string | null;
  observedTargetSnapshotFingerprint?: string | null;
  expectedStateDescriptor?: string | null;
  status: string;
  startedBy: string;
  startedUtc: string;
  snapshotCapturedUtc?: string | null;
  completedUtc?: string | null;
  schemaVersion: string;
  policyVersion: string;
  fingerprint: string;
  failureCode?: string | null;
  failureMessage?: string | null;
  summary: VerificationSummaryDto;
  steps: StepVerificationDto[];
  unexpectedChanges: UnexpectedChangeDto[];
  findings: VerificationFindingDto[];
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

export async function verifyDeployment(
  getConfig: () => Promise<OpenApiConfig>,
  deploymentId: string,
  signal?: AbortSignal,
): Promise<VerificationDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/deployments/${deploymentId}/verify`,
    {
      method: "POST",
      headers: await authHeaders(getConfig),
      signal,
    },
  );
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Verify failed (${response.status}): ${body}`);
  }
  return (await response.json()) as VerificationDto;
}

export async function listVerifications(
  getConfig: () => Promise<OpenApiConfig>,
  deploymentId: string,
  signal?: AbortSignal,
): Promise<VerificationDto[]> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/deployments/${deploymentId}/verifications`,
    { headers: await authHeaders(getConfig), signal },
  );
  if (!response.ok) {
    throw new Error(`List verifications failed (${response.status})`);
  }
  return (await response.json()) as VerificationDto[];
}

export async function getVerification(
  getConfig: () => Promise<OpenApiConfig>,
  verificationId: string,
  signal?: AbortSignal,
): Promise<VerificationDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(
    `${base}/umbraco/management/api/v1.0/umbfy/environment-manager/verifications/${verificationId}`,
    { headers: await authHeaders(getConfig), signal },
  );
  if (!response.ok) {
    throw new Error(`Fetch verification failed (${response.status})`);
  }
  return (await response.json()) as VerificationDto;
}
