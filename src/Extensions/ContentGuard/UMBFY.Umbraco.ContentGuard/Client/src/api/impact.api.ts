import { attachLicenceDenial, type ContentGuardRequestError } from "./licence-denied.js";
export type ImpactDirection = "inbound" | "outbound" | "both";
export type ImpactRisk = "low" | "medium" | "high" | "indeterminate";
export type ImpactRiskReason =
  | "lowNoSignificantInbound"
  | "mediumReferencedByContent"
  | "mediumRestrictedImpact"
  | "mediumMultipleCultures"
  | "highReferencedByPublishedContent"
  | "highUnhealthyRelationships"
  | "highRestrictedPublishedInbound"
  | "indeterminateIndex"
  | "indeterminateTruncated";
export type ImpactIndexStatus = "healthy" | "rebuilding" | "unhealthy" | "unavailable";
export type ImpactQueryStatus = "success" | "rootNotFound" | "indeterminate";
export type ImpactRelationshipHealth =
  | "healthy"
  | "missing"
  | "trashed"
  | "unpublished"
  | "cultureInvalid"
  | "unresolvable"
  | "indeterminate";

export type ImpactSourceKind = "content" | "media";

export interface DependencyImpactSummaryDto {
  directInboundCount: number;
  directOutboundCount: number;
  unhealthyRelationshipCount: number;
  contentRelationshipCount: number;
  mediaRelationshipCount: number;
  culturesAffected: string[];
  highestVisibleRisk: ImpactRisk;
  riskReason: ImpactRiskReason;
  hasRestrictedImpact: boolean;
  isTruncated: boolean;
}

export interface DependencyImpactItemDto {
  direction: "inbound" | "outbound";
  sourceKey?: string | null;
  targetKey?: string | null;
  sourceKind: ImpactSourceKind;
  targetKind: ImpactSourceKind;
  sourceName?: string | null;
  targetName?: string | null;
  sourceState?: string | null;
  targetState?: string | null;
  dependencyType: string;
  propertyAlias: string;
  propertyName?: string | null;
  dependencyPath: string;
  dependencyPathDisplay: string;
  culture?: string | null;
  segment?: string | null;
  effectiveCulture?: string | null;
  findingCodes: string[];
  health: ImpactRelationshipHealth;
  canNavigateSource: boolean;
  canNavigateTarget: boolean;
  depth: number;
  isRestricted: boolean;
  edgeKey: string;
}

export interface DependencyImpactResponseDto {
  status: ImpactQueryStatus;
  indexStatus: ImpactIndexStatus;
  risk: ImpactRisk;
  riskReason?: ImpactRiskReason;
  rootKey?: string | null;
  rootKind?: ImpactSourceKind | null;
  rootName?: string | null;
  rootState?: string | null;
  summary: DependencyImpactSummaryDto;
  items: DependencyImpactItemDto[];
  visibleTotal: number;
  skip: number;
  take: number;
  requestedDepth: number;
  isTruncated: boolean;
}

export interface DependencyImpactQuery {
  rootKey: string;
  rootKind: ImpactSourceKind;
  direction?: ImpactDirection;
  depth?: number;
  skip?: number;
  take?: number;
  culture?: string;
  dependencyType?: string;
  health?: string;
  findingCode?: string;
  signal?: AbortSignal;
}

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

/**
 * Authenticated Management API client for Content Guard Dependency Impact.
 */
export async function fetchDependencyImpact(
  getConfig: () => Promise<AuthConfig>,
  query: DependencyImpactQuery,
): Promise<DependencyImpactResponseDto> {
  const config = await getConfig();
  const base = config.base ?? "";
  const params = new URLSearchParams({
    rootKey: query.rootKey,
    rootKind: query.rootKind,
    direction: query.direction ?? "both",
    depth: String(query.depth ?? 1),
    skip: String(query.skip ?? 0),
    take: String(query.take ?? 25),
  });
  if (query.culture) params.set("culture", query.culture);
  if (query.dependencyType) params.set("dependencyType", query.dependencyType);
  if (query.health) params.set("health", query.health);
  if (query.findingCode) params.set("findingCode", query.findingCode);

  const token = (await config.token()) ?? "";
  const response = await fetch(
    `${base}/umbraco/management/api/v1/umbfy/content-guard/impact?${params}`,
    {
      method: "GET",
      credentials: config.credentials ?? "include",
      headers: {
        Accept: "application/json",
        Authorization: `Bearer ${token}`,
      },
      signal: query.signal,
    },
  );

  if (!response.ok) {
    const error = new Error(`Dependency Impact request failed (${response.status})`) as ContentGuardRequestError;
    error.status = response.status;
    throw await attachLicenceDenial(error, response);
  }

  return (await response.json()) as DependencyImpactResponseDto;
}
