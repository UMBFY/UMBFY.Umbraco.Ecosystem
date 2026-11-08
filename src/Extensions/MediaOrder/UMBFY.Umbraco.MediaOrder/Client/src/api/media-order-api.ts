export type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

export type MediaSortField =
  | "name"
  | "createDate"
  | "updateDate"
  | "umbracoBytes"
  | "umbracoWidth"
  | "umbracoHeight"
  | "resolution"
  | "umbracoExtension"
  | "mediaType"
  | "manual";

export interface MediaOrderSortOptionDto {
  field: MediaSortField | string;
  label: string;
  defaultDirection: "asc" | "desc";
  requiresIndex?: boolean;
}

export interface MediaOrderFeatureFlagsDto {
  folderPreferences: boolean;
  advancedFilters: boolean;
  favorites: boolean;
  smartCollections: boolean;
  duplicateDetection: boolean;
  metadataIndexing: boolean;
  insights: boolean;
  contentGuardIntegration: boolean;
}

export interface MediaOrderLimitsDto {
  maxPageSize: number;
  maxBatchSize: number;
  largeFileThresholdBytes: number;
}

export interface MediaOrderConfigurationDto {
  defaultSortField: MediaSortField | string;
  defaultSortDirection: "asc" | "desc";
  rememberUserChoice: boolean;
  sortOptions: MediaOrderSortOptionDto[];
  features: MediaOrderFeatureFlagsDto;
  limits: MediaOrderLimitsDto;
}

export interface MediaQueryRequestDto {
  folderKey?: string | null;
  includeDescendants?: boolean;
  search?: string | null;
  sortField?: string | null;
  sortDirection?: string | null;
  skip?: number;
  take?: number;
  mediaTypeAliases?: string[];
  extensions?: string[];
  mimeTypes?: string[];
  minFileSizeBytes?: number | null;
  maxFileSizeBytes?: number | null;
  createdAfterUtc?: string | null;
  createdBeforeUtc?: string | null;
  updatedAfterUtc?: string | null;
  updatedBeforeUtc?: string | null;
  minWidth?: number | null;
  maxWidth?: number | null;
  minHeight?: number | null;
  maxHeight?: number | null;
  aspectRatio?: number | null;
  animatedOnly?: boolean | null;
  missingMetadataOnly?: boolean | null;
  exactDuplicatesOnly?: boolean | null;
  potentiallyUnusedOnly?: boolean | null;
  favoritesOnly?: boolean | null;
  smartCollection?: string | null;
}

export interface MediaQueryItemDto {
  mediaKey: string;
  name: string;
  mediaTypeAlias: string;
  extension?: string | null;
  mimeType?: string | null;
  fileSizeBytes?: number | null;
  width?: number | null;
  height?: number | null;
  createDateUtc: string;
  updateDateUtc: string;
  parentKey?: string | null;
  isFavorite: boolean;
  contentHash?: string | null;
  duplicateCount: number;
  indexStatus: string;
}

export interface MediaQueryResultDto {
  items: MediaQueryItemDto[];
  total: number;
  skip: number;
  take: number;
}

export interface MediaInsightsDto {
  totalItems: number;
  totalBytes: number;
  countByMediaType: Record<string, number>;
  largeFileCount: number;
  missingMetadataCount: number;
  duplicateGroupCount: number;
  largeFileThresholdBytes: number;
  duplicateDetectionEnabled: boolean;
}

export interface MediaPreviewDto {
  mediaKey: string;
  name: string;
  mediaTypeAlias: string;
  extension?: string | null;
  mimeType?: string | null;
  fileSizeBytes?: number | null;
  width?: number | null;
  height?: number | null;
  createDateUtc?: string | null;
  updateDateUtc?: string | null;
  parentKey?: string | null;
  isFavorite: boolean;
  contentHash?: string | null;
  indexStatus?: string | null;
  hashAlgorithm?: string | null;
}

export interface MediaDuplicateGroupDto {
  contentHash: string;
  count: number;
  totalBytes: number;
  reclaimableBytes: number;
  items: MediaQueryItemDto[];
}

export interface MediaDuplicateReportDto {
  groups: MediaDuplicateGroupDto[];
  totalGroups: number;
  skip: number;
  take: number;
}

export interface MediaSavedSearchDto {
  searchKey: string;
  name: string;
  definitionJson: string;
  createdUtc: string;
  updatedUtc: string;
}

async function authHeaders(getConfig: () => Promise<AuthConfig>): Promise<{
  base: string;
  headers: Record<string, string>;
  credentials: RequestCredentials;
}> {
  const config = await getConfig();
  const token = (await config.token()) ?? "";
  return {
    base: config.base ?? "",
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "application/json",
      Authorization: `Bearer ${token}`,
    },
  };
}

async function requestJson<T>(
  getConfig: () => Promise<AuthConfig>,
  path: string,
  init?: RequestInit,
): Promise<T> {
  const { base, headers, credentials } = await authHeaders(getConfig);
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/media-order${path}`, {
    ...init,
    credentials,
    headers: {
      ...headers,
      ...(init?.headers ?? {}),
    },
  });

  if (!response.ok) {
    const error = new Error(`Media Order request failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }

  if (response.status === 204) {
    return undefined as T;
  }

  return (await response.json()) as T;
}

export function fetchConfiguration(getConfig: () => Promise<AuthConfig>) {
  return requestJson<MediaOrderConfigurationDto>(getConfig, "/configuration");
}

export function queryMedia(getConfig: () => Promise<AuthConfig>, body: MediaQueryRequestDto) {
  return requestJson<MediaQueryResultDto>(getConfig, "/query", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}

export function fetchInsights(getConfig: () => Promise<AuthConfig>) {
  return requestJson<MediaInsightsDto>(getConfig, "/insights");
}

export function fetchDuplicates(getConfig: () => Promise<AuthConfig>, skip = 0, take = 25) {
  return requestJson<MediaDuplicateReportDto>(
    getConfig,
    `/duplicates?skip=${skip}&take=${take}`,
  );
}

export function fetchPreview(getConfig: () => Promise<AuthConfig>, mediaKey: string) {
  return requestJson<MediaPreviewDto>(getConfig, `/media/${mediaKey}/preview`);
}

export function addFavorite(getConfig: () => Promise<AuthConfig>, mediaKey: string) {
  return requestJson<void>(getConfig, `/favorites/${mediaKey}`, { method: "POST" });
}

export function removeFavorite(getConfig: () => Promise<AuthConfig>, mediaKey: string) {
  return requestJson<void>(getConfig, `/favorites/${mediaKey}`, { method: "DELETE" });
}

export function listFavorites(getConfig: () => Promise<AuthConfig>, skip = 0, take = 50) {
  return requestJson<{ mediaKeys: string[]; total: number }>(
    getConfig,
    `/favorites?skip=${skip}&take=${take}`,
  );
}

export function listSavedSearches(getConfig: () => Promise<AuthConfig>) {
  return requestJson<MediaSavedSearchDto[]>(getConfig, "/saved-searches");
}

export function createSavedSearch(
  getConfig: () => Promise<AuthConfig>,
  name: string,
  definitionJson: string,
) {
  return requestJson<MediaSavedSearchDto>(getConfig, "/saved-searches", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ name, definitionJson }),
  });
}

export function deleteSavedSearch(getConfig: () => Promise<AuthConfig>, searchKey: string) {
  return requestJson<void>(getConfig, `/saved-searches/${searchKey}`, { method: "DELETE" });
}

/** Matches MediaRenamePattern enum: Product=0, Campaign=1, OriginalNameNumber=2 */
export type MediaRenamePattern = 0 | 1 | 2;

export interface MediaRenameRequestDto {
  mediaKeys: string[];
  pattern: MediaRenamePattern;
  startNumber?: number;
  numberPadding?: number;
  campaignDate?: string | null;
}

export interface MediaRenamePreviewItemDto {
  mediaKey: string;
  originalName: string;
  proposedName: string;
  authorized: boolean;
}

export interface MediaBulkItemResultDto {
  mediaKey: string;
  success: boolean;
  errorCode?: string | null;
  detail?: string | null;
}

export interface MediaBulkOperationResultDto {
  operationKey: string;
  operationType: string;
  status: string;
  totalCount: number;
  successCount: number;
  failureCount: number;
  summary?: string | null;
  items: MediaBulkItemResultDto[];
}

export function previewBulkRename(
  getConfig: () => Promise<AuthConfig>,
  body: MediaRenameRequestDto,
) {
  return requestJson<MediaRenamePreviewItemDto[]>(getConfig, "/bulk/rename/preview", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}

export function executeBulkRename(
  getConfig: () => Promise<AuthConfig>,
  body: MediaRenameRequestDto,
) {
  return requestJson<MediaBulkOperationResultDto>(getConfig, "/bulk/rename", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(body),
  });
}

export function bulkAddFavorites(getConfig: () => Promise<AuthConfig>, mediaKeys: string[]) {
  return requestJson<MediaBulkOperationResultDto>(getConfig, "/bulk/favorites/add", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ mediaKeys }),
  });
}

export function bulkRemoveFavorites(getConfig: () => Promise<AuthConfig>, mediaKeys: string[]) {
  return requestJson<MediaBulkOperationResultDto>(getConfig, "/bulk/favorites/remove", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ mediaKeys }),
  });
}

export function bulkMove(
  getConfig: () => Promise<AuthConfig>,
  mediaKeys: string[],
  targetFolderKey?: string | null,
) {
  return requestJson<MediaBulkOperationResultDto>(getConfig, "/bulk/move", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ mediaKeys, targetFolderKey: targetFolderKey ?? null }),
  });
}
