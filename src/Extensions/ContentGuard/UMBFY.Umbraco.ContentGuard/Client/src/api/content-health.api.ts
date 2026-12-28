import { attachLicenceDenial, type ContentGuardRequestError } from "./licence-denied.js";
export type ContentHealthStatus =
  | "healthy"
  | "issuesFound"
  | "restrictedOnly"
  | "indeterminate";

export type ContentHealthIndexStatus =
  | "healthy"
  | "rebuilding"
  | "unhealthy"
  | "unavailable";

export interface ContentHealthSummaryDto {
  visibleIssueCount: number;
  missingTargetCount: number;
  trashedTargetCount: number;
  unpublishedTargetCount: number;
  unavailableMediaCount: number;
  unresolvableDependencyCount: number;
  targetCultureMissingCount: number;
  targetCultureUnpublishedCount: number;
  cultureFallbackUnavailableCount: number;
  hasRestrictedFindings: boolean;
}

export interface ContentHealthItemDto {
  sourceKey: string;
  sourceKind: "content" | "media";
  sourceName: string;
  sourceContentTypeAlias?: string | null;
  sourceState: string;
  propertyAlias: string;
  propertyName?: string | null;
  dependencyPath: string;
  dependencyPathDisplay: string;
  culture?: string | null;
  segment?: string | null;
  findingCode: string;
  severity: string;
  targetKind: "content" | "media";
  targetState?: string | null;
  targetName?: string | null;
  targetKey?: string | null;
  effectiveCulture?: string | null;
  canNavigateSource: boolean;
  canNavigateTarget: boolean;
  hasRestrictedFinding: boolean;
}

export interface ContentHealthResponseDto {
  status: ContentHealthStatus;
  indexStatus: ContentHealthIndexStatus;
  lastSuccessfulIndexUtc?: string | null;
  lastRebuildCompletedUtc?: string | null;
  edgeCount?: number;
  sourceCount?: number;
  lastErrorSummary?: string | null;
  canRebuildIndex?: boolean;
  rebuildRequired?: boolean;
  rebuildStartedUtc?: string | null;
  rebuildProcessedSources?: number | null;
  rebuildTotalSources?: number | null;
  rebuildLastProgressUtc?: string | null;
  summary: ContentHealthSummaryDto;
  items: ContentHealthItemDto[];
  visibleTotal: number;
  skip: number;
  take: number;
  license?: ContentGuardLicenseStatusDto | null;
}

export interface ContentGuardLicenseStatusDto {
  state: string;
  isUsable: boolean;
  reason?: string | null;
  validUntil?: string | null;
  lastValidatedUtc?: string | null;
  planName?: string | null;
  manageSubscriptionUrl?: string | null;
}

export interface ContentHealthQuery {
  skip?: number;
  take?: number;
  findingCode?: string;
  severity?: string;
  sourceKind?: string;
  culture?: string;
  sourceState?: string;
  targetState?: string;
  signal?: AbortSignal;
}

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

export async function fetchContentHealth(
  getConfig: () => Promise<AuthConfig>,
  query: ContentHealthQuery = {},
): Promise<ContentHealthResponseDto> {
  const config = await getConfig();
  const base = config.base ?? "";
  const params = new URLSearchParams({
    skip: String(query.skip ?? 0),
    take: String(query.take ?? 25),
  });
  if (query.findingCode) params.set("findingCode", query.findingCode);
  if (query.severity) params.set("severity", query.severity);
  if (query.sourceKind) params.set("sourceKind", query.sourceKind);
  if (query.culture) params.set("culture", query.culture);
  if (query.sourceState) params.set("sourceState", query.sourceState);
  if (query.targetState) params.set("targetState", query.targetState);

  const token = (await config.token()) ?? "";
  const response = await fetch(
    `${base}/umbraco/management/api/v1/umbfy/content-guard/health?${params}`,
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
    const error = new Error(`Content Health request failed (${response.status})`) as ContentGuardRequestError;
    error.status = response.status;
    throw await attachLicenceDenial(error, response);
  }

  return (await response.json()) as ContentHealthResponseDto;
}

export function buildContentHealthQueryParams(query: ContentHealthQuery): URLSearchParams {
  const params = new URLSearchParams({
    skip: String(query.skip ?? 0),
    take: String(query.take ?? 25),
  });
  if (query.findingCode) params.set("findingCode", query.findingCode);
  if (query.sourceKind) params.set("sourceKind", query.sourceKind);
  if (query.culture) params.set("culture", query.culture);
  return params;
}
