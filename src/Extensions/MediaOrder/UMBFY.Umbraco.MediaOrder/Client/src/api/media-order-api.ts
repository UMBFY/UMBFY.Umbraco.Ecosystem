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
  importOperationKey?: string | null;
  indexFailedOnly?: boolean | null;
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

export interface MediaInsightTypeStatDto {
  mediaTypeAlias: string;
  count: number;
  totalBytes: number;
}

export interface MediaInsightFileItemDto {
  mediaKey: string;
  name: string;
  fileSizeBytes: number;
  extension?: string | null;
  mediaTypeAlias?: string | null;
  createDateUtc?: string | null;
}

export interface MediaInsightsDto {
  totalItems: number;
  totalBytes: number;
  countByMediaType: Record<string, number>;
  types?: MediaInsightTypeStatDto[];
  largeFileCount: number;
  missingMetadataCount: number;
  duplicateGroupCount: number;
  largeFileThresholdBytes: number;
  duplicateDetectionEnabled: boolean;
  isScoped?: boolean;
  failedCount?: number;
  largestFiles?: MediaInsightFileItemDto[];
  recentUploads?: MediaInsightFileItemDto[];
}

export interface MediaIndexHealthDto {
  enabled: boolean;
  rebuildState: "Pending" | "Running" | "Complete" | string;
  processed: number;
  total: number;
  startedUtc?: string | null;
  completedUtc?: string | null;
  files: number;
  folders: number;
  hashPending: number;
  failed: number;
  withoutPath: number;
  lastIndexedUtc?: string | null;
  isComplete: boolean;
}

export interface MediaTypeLabelDto {
  alias: string;
  name: string;
  icon?: string | null;
  isFolder: boolean;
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

export function fetchIndexStatus(getConfig: () => Promise<AuthConfig>) {
  return requestJson<MediaIndexHealthDto>(getConfig, "/index/status");
}

export function requestIndexRebuild(getConfig: () => Promise<AuthConfig>) {
  return requestJson<void>(getConfig, "/index/rebuild", { method: "POST" });
}

export function fetchMediaTypeLabels(getConfig: () => Promise<AuthConfig>) {
  return requestJson<MediaTypeLabelDto[]>(getConfig, "/configuration/media-types");
}

/** Downloads a CSV endpoint through the authenticated fetch and saves it with the given file name. */
export async function downloadCsv(getConfig: () => Promise<AuthConfig>, path: string, fileName: string) {
  const { base, headers, credentials } = await authHeaders(getConfig);
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/media-order${path}`, {
    credentials,
    headers: { ...headers, Accept: "text/csv" },
  });
  if (!response.ok) {
    throw new Error(`Export failed (${response.status})`);
  }
  saveBlob(await response.blob(), fileName);
}

export async function exportSelectionCsv(getConfig: () => Promise<AuthConfig>, mediaKeys: string[]) {
  const { base, headers, credentials } = await authHeaders(getConfig);
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/media-order/bulk/export-csv`, {
    method: "POST",
    credentials,
    headers: { ...headers, Accept: "text/csv", "Content-Type": "application/json" },
    body: JSON.stringify({ mediaKeys }),
  });
  if (!response.ok) {
    throw new Error(`Export failed (${response.status})`);
  }
  saveBlob(await response.blob(), "media-order-selection.csv");
}

/** Short, user-facing message for a failed request (never raw stack traces or server paths). */
export function describeError(error: unknown, fallback: string): string {
  const status = (error as { status?: number } | undefined)?.status;
  if (status === 401) return "Your session has expired. Sign in again to continue.";
  if (status === 403) return "You don't have permission for this. Ask an administrator for Media section access.";
  if (status === 404) return "This item no longer exists.";
  if (status === 409) return "Someone else changed this at the same time. Refresh and try again.";
  if (status && status >= 500) return `${fallback} The server reported an error; check the Umbraco log for details.`;
  return fallback;
}

export function saveBlob(blob: Blob, fileName: string) {
  const url = URL.createObjectURL(blob);
  const anchor = document.createElement("a");
  anchor.href = url;
  anchor.download = fileName;
  document.body.appendChild(anchor);
  anchor.click();
  anchor.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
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

// ---------------------------------------------------------------------------------------------------------------
// Smart Folder Import
// ---------------------------------------------------------------------------------------------------------------

export type FolderConflictPolicy = "merge" | "rename" | "skip";
export type FileConflictPolicy = "skip" | "rename" | "keepBoth";

export interface MediaImportPlanRequestDto {
  operationKey: string;
  destinationKey?: string | null;
  includeRoot: boolean;
  folderConflict: FolderConflictPolicy;
  fileConflict: FileConflictPolicy;
  files: Array<{ clientItemId: string; relativePath: string; sizeBytes: number; contentHash?: string | null }>;
}

export interface MediaImportPlanFolderDto {
  clientItemId: string;
  path: string;
  parentClientItemId?: string | null;
  name: string;
  finalName: string;
  action: string;
  depth: number;
  reason?: string | null;
}

export interface MediaImportPlanFileDto {
  clientItemId: string;
  path: string;
  parentClientItemId?: string | null;
  name: string;
  finalName: string;
  action: string;
  mediaTypeAlias?: string | null;
  mediaTypeName?: string | null;
  mediaTypeKey?: string | null;
  sizeBytes: number;
  errorCode?: string | null;
  reason?: string | null;
  existingCopies?: number;
}

export interface MediaImportPlanSummaryDto {
  foldersToCreate: number;
  foldersReused: number;
  foldersSkipped: number;
  filesToUpload: number;
  filesRenamed: number;
  filesSkipped: number;
  filesRejected: number;
  bytesToUpload: number;
  filesAlreadyInLibrary?: number;
  duplicatesInSelection?: number;
}

export interface MediaImportPlanDto {
  operationKey: string;
  destinationName?: string | null;
  rootName?: string | null;
  folders: MediaImportPlanFolderDto[];
  files: MediaImportPlanFileDto[];
  summary: MediaImportPlanSummaryDto;
  warnings: string[];
}

export interface MediaImportItemResultDto {
  clientItemId: string;
  status: "Pending" | "Created" | "Reused" | "Skipped" | "Failed" | string;
  mediaKey?: string | null;
  errorCode?: string | null;
  detail?: string | null;
}

export interface MediaImportStatusDto {
  operationKey: string;
  status: "Planned" | "Running" | "Completed" | "CompletedWithErrors" | "Cancelled" | string;
  rootName?: string | null;
  destinationKey?: string | null;
  startedUtc: string;
  completedUtc?: string | null;
  totalFiles: number;
  totalFolders: number;
  totalBytes: number;
  created: number;
  reused: number;
  skipped: number;
  failed: number;
  pending: number;
  cancelRequested: boolean;
  items: MediaImportItemResultDto[];
}

async function postJson<T>(getConfig: () => Promise<AuthConfig>, path: string, body?: unknown): Promise<T> {
  const { base, headers, credentials } = await authHeaders(getConfig);
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/media-order${path}`, {
    method: "POST",
    credentials,
    headers: { ...headers, "Content-Type": "application/json" },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    let title: string | undefined;
    try {
      title = ((await response.json()) as { title?: string }).title;
    } catch {
      title = undefined;
    }
    const error = new Error(title ?? `Request failed (${response.status})`) as Error & { status?: number; userMessage?: string };
    error.status = response.status;
    error.userMessage = title;
    throw error;
  }
  return (await response.json()) as T;
}

export function planImport(getConfig: () => Promise<AuthConfig>, request: MediaImportPlanRequestDto) {
  return postJson<MediaImportPlanDto>(getConfig, "/import/plan", request);
}

export function startImport(getConfig: () => Promise<AuthConfig>, request: MediaImportPlanRequestDto) {
  return postJson<MediaImportPlanDto>(getConfig, "/import/start", request);
}

export function createImportFolders(getConfig: () => Promise<AuthConfig>, operationKey: string) {
  return postJson<MediaImportItemResultDto[]>(getConfig, `/import/${operationKey}/folders`);
}

export function importFile(
  getConfig: () => Promise<AuthConfig>,
  operationKey: string,
  clientItemId: string,
  temporaryFileId: string,
) {
  return postJson<MediaImportItemResultDto>(
    getConfig,
    `/import/${operationKey}/files/${encodeURIComponent(clientItemId)}`,
    { temporaryFileId },
  );
}

export function completeImport(
  getConfig: () => Promise<AuthConfig>,
  operationKey: string,
  failures: Array<{ clientItemId: string; reason?: string }>,
) {
  return postJson<MediaImportStatusDto>(getConfig, `/import/${operationKey}/complete`, { failures });
}

export function cancelImport(getConfig: () => Promise<AuthConfig>, operationKey: string) {
  return postJson<MediaImportStatusDto>(getConfig, `/import/${operationKey}/cancel`);
}

export function fetchImportHistory(getConfig: () => Promise<AuthConfig>, take = 10) {
  return requestJson<MediaImportStatusDto[]>(getConfig, `/import/history?take=${take}`);
}

export function downloadImportReport(getConfig: () => Promise<AuthConfig>, operationKey: string) {
  return downloadCsv(getConfig, `/import/${operationKey}/report`, "media-folder-import-report.csv");
}

export interface MediaReplacementResultDto {
  mediaKey: string;
  success: boolean;
  errorCode?: string | null;
  detail?: string | null;
}

/** Replaces the file of an existing media item (same key, URL path may change with the file name). */
export async function replaceMediaFile(getConfig: () => Promise<AuthConfig>, mediaKey: string, file: File) {
  const { base, headers, credentials } = await authHeaders(getConfig);
  const body = new FormData();
  body.append("file", file, file.name);
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/media-order/media/${mediaKey}/replace`, {
    method: "POST",
    credentials,
    headers,
    body,
  });
  if (response.ok) {
    return (await response.json()) as MediaReplacementResultDto;
  }
  let detail: MediaReplacementResultDto | undefined;
  try {
    detail = (await response.json()) as MediaReplacementResultDto;
  } catch {
    detail = undefined;
  }
  const error = new Error(detail?.detail ?? `Replace failed (${response.status})`) as Error & {
    status?: number;
    userMessage?: string;
    errorCode?: string | null;
  };
  error.status = response.status;
  error.userMessage = detail?.detail ?? undefined;
  error.errorCode = detail?.errorCode;
  throw error;
}

export interface MediaImportDefaultDestinationDto {
  /** null = Media root. */
  key: string | null;
  name: string | null;
  /** The preferred folder is off limits for this user; one of their own is used instead. */
  isFallback: boolean;
  canUseRoot: boolean;
}

/** Where uploads go for the current user: the preferred folder when they may use it, otherwise one of their own. */
export function fetchDefaultDestination(getConfig: () => Promise<AuthConfig>, preferredKey: string | null) {
  const query = preferredKey ? `?preferredKey=${encodeURIComponent(preferredKey)}` : "";
  return requestJson<MediaImportDefaultDestinationDto>(getConfig, `/import/destination${query}`);
}

export function resolveImportDestination(
  getConfig: () => Promise<AuthConfig>,
  baseKey: string | null,
  segments: string[],
) {
  return postJson<{ key: string; name: string }>(getConfig, "/import/destination", { baseKey, segments });
}
