const API_BASE = "/umbraco/management/api/v1.0/umbfy/environment-manager";

export type RiskFactorDto = {
  code: string;
  contribution: number;
  message: string;
  evidence?: string | null;
  blocksAutomaticPlanning: boolean;
};

export type ImpactFindingDto = {
  id: string;
  differenceStableKey: string;
  kind: string;
  differenceState: string;
  displayName: string;
  changeNature: string;
  riskLevel: string;
  riskScore: number;
  disposition: string;
  blocksAutomaticPlanning: boolean;
  directDependentCount: number;
  transitiveDependentCount: number;
  directDependents: string[];
  transitiveDependents: string[];
  missingDependencies: string[];
  brokenDependencies: string[];
  destructiveChanges: { code: string; description: string; evidencePath?: string | null }[];
  riskFactors: RiskFactorDto[];
  reasons: string[];
  evidence: string[];
};

export type ImpactAnalysisDto = {
  id: string;
  comparisonId: string;
  impactFingerprint: string;
  policyVersion: string;
  targetHasActiveDrift: boolean;
  summary: {
    totalChanges: number;
    info: number;
    low: number;
    medium: number;
    high: number;
    critical: number;
    blocking: number;
    advisory: number;
    destructiveChanges: number;
    missingDependencies: number;
    overallRisk: string;
    planningReadiness: string;
  };
  findings: ImpactFindingDto[];
};

type AuthConfig = { base?: string; token: () => Promise<string | undefined> };

async function authHeaders(getConfig: () => Promise<AuthConfig>): Promise<HeadersInit> {
  const config = await getConfig();
  const token = await config.token();
  return {
    Accept: "application/json",
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
  };
}

export async function fetchComparisonImpact(
  getConfig: () => Promise<AuthConfig>,
  comparisonId: string,
  signal?: AbortSignal,
): Promise<ImpactAnalysisDto> {
  const headers = await authHeaders(getConfig);
  const response = await fetch(`${API_BASE}/comparisons/${comparisonId}/impact`, { headers, signal });
  if (!response.ok) {
    throw new Error(`Impact analysis failed (${response.status})`);
  }
  return (await response.json()) as ImpactAnalysisDto;
}
