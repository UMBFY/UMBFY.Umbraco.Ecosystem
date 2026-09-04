export type PublishGuardDecision =
  | "safe"
  | "warning"
  | "requiresConfirmation"
  | "blocked"
  | "indeterminate";

export interface PublishGuardFindingDto {
  code: string;
  severity: string;
  targetKey?: string | null;
  targetKind: string;
  targetName?: string | null;
  propertyAlias: string;
  propertyName?: string | null;
  dependencyPath: string;
  dependencyPathDisplay: string;
  dependencyType: string;
  culture?: string | null;
  segment?: string | null;
  targetState?: string | null;
  effectiveCulture?: string | null;
  canNavigate: boolean;
}

export interface PublishGuardTargetDto {
  sourceKey: string;
  decision: PublishGuardDecision;
  reason: string;
  fingerprint: string;
  context: string;
  visibleFindingTotal: number;
  hasRestrictedFindings: boolean;
  visibleFindings: PublishGuardFindingDto[];
}

export interface PublishGuardBulkDto {
  targets: PublishGuardTargetDto[];
  anyBlocked: boolean;
  anyRequiresConfirmation: boolean;
  allSafeOrWarning: boolean;
}

export interface PublishGuardConfirmDto {
  confirmed: boolean;
  fingerprint: string;
  context: string;
}

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

async function authorizedFetch(
  getConfig: () => Promise<AuthConfig>,
  path: string,
  init: RequestInit,
): Promise<Response> {
  const config = await getConfig();
  const base = config.base ?? "";
  const token = (await config.token()) ?? "";
  return fetch(`${base}${path}`, {
    ...init,
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "application/json",
      "Content-Type": "application/json",
      Authorization: `Bearer ${token}`,
      ...(init.headers ?? {}),
    },
  });
}

export async function evaluatePublishGuard(
  getConfig: () => Promise<AuthConfig>,
  sources: Array<{ sourceKey: string; cultures?: string[] | null }>,
  signal?: AbortSignal,
): Promise<PublishGuardBulkDto> {
  const response = await authorizedFetch(
    getConfig,
    "/umbraco/management/api/v1/umbfy/content-guard/publish-guard/evaluate",
    {
      method: "POST",
      body: JSON.stringify({ sources }),
      signal,
    },
  );

  if (!response.ok) {
    const error = new Error(`Publish Guard evaluate failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }

  return (await response.json()) as PublishGuardBulkDto;
}

export async function confirmPublishGuard(
  getConfig: () => Promise<AuthConfig>,
  request: {
    sourceKey: string;
    fingerprint: string;
    context: string;
    cultures?: string[] | null;
  },
  signal?: AbortSignal,
): Promise<PublishGuardConfirmDto> {
  const response = await authorizedFetch(
    getConfig,
    "/umbraco/management/api/v1/umbfy/content-guard/publish-guard/confirm",
    {
      method: "POST",
      body: JSON.stringify(request),
      signal,
    },
  );

  if (!response.ok && response.status !== 409) {
    const error = new Error(`Publish Guard confirm failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }

  return (await response.json()) as PublishGuardConfirmDto;
}

/**
 * Returns true when Publish Guard requires an interrupting modal before continuing.
 */
export function publishGuardNeedsInterruption(decision: PublishGuardDecision | undefined): boolean {
  return (
    decision === "warning" ||
    decision === "requiresConfirmation" ||
    decision === "blocked" ||
    decision === "indeterminate"
  );
}
