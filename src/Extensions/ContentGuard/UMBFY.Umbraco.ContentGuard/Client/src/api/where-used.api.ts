export type WhereUsedSourceKind = "content" | "media";

export type WhereUsedPublishedState =
  | "Published"
  | "Draft"
  | "Trashed"
  | "Missing";

export interface WhereUsedItemDto {
  sourceKey: string;
  sourceName: string;
  sourceKind: WhereUsedSourceKind;
  contentTypeAlias?: string | null;
  propertyAlias: string;
  propertyName?: string | null;
  dependencyPath: string;
  dependencyPathDisplay: string;
  dependencyType: string;
  culture?: string | null;
  segment?: string | null;
  publishedState: WhereUsedPublishedState;
  canNavigate: boolean;
}

export interface WhereUsedResponseDto {
  targetKey: string;
  targetKind: WhereUsedSourceKind;
  items: WhereUsedItemDto[];
  total: number;
  skip: number;
  take: number;
  indexHealthy: boolean;
  indexMayBeStale: boolean;
}

export interface WhereUsedQuery {
  targetKey: string;
  targetKind: WhereUsedSourceKind;
  skip?: number;
  take?: number;
  signal?: AbortSignal;
}

/**
 * Authenticated Management API client for Content Guard Where Used.
 */
export async function fetchWhereUsed(
  getConfig: () => Promise<{
    base?: string;
    token: () => Promise<string | undefined>;
    credentials?: RequestCredentials;
  }>,
  query: WhereUsedQuery,
): Promise<WhereUsedResponseDto> {
  const config = await getConfig();
  const base = config.base ?? "";
  const params = new URLSearchParams({
    targetKey: query.targetKey,
    targetKind: query.targetKind,
    skip: String(query.skip ?? 0),
    take: String(query.take ?? 25),
  });

  const token = (await config.token()) ?? "";
  const response = await fetch(
    `${base}/umbraco/management/api/v1/umbfy/content-guard/where-used?${params}`,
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
    const error = new Error(`Where Used request failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }

  return (await response.json()) as WhereUsedResponseDto;
}
