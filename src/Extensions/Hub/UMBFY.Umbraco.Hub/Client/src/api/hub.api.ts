export type HubPackageStatus = "Active" | "Warning" | "Error" | "Disabled";

export interface HubPackageDto {
  id: string;
  name: string;
  description: string;
  version: string;
  icon?: string | null;
  documentationUrl?: string | null;
  status: HubPackageStatus | string;
  capabilities: string[];
}

export interface HubPackagesResponseDto {
  items: HubPackageDto[];
  total: number;
}

export interface HubSummaryDto {
  hubVersion: string;
  installedPackageCount: number;
  activePackageCount: number;
  warningPackageCount: number;
  errorPackageCount: number;
  disabledPackageCount: number;
}

export interface HubConfigurationListItemDto {
  packageId: string;
  name: string;
  description?: string | null;
  icon?: string | null;
  canConfigure: boolean;
}

export interface HubConfigurationListDto {
  items: HubConfigurationListItemDto[];
  total: number;
}

export interface HubConfigurationSelectOptionDto {
  value: string;
  label: string;
}

export interface HubConfigurationFieldDto {
  key: string;
  label: string;
  description?: string | null;
  type: string;
  required: boolean;
  readOnly: boolean;
  sensitive: boolean;
  min?: number | null;
  max?: number | null;
  options?: HubConfigurationSelectOptionDto[] | null;
}

export interface HubConfigurationCategoryDto {
  id: string;
  name: string;
  description?: string | null;
  fields: HubConfigurationFieldDto[];
}

export interface HubConfigurationDetailDto {
  packageId: string;
  title: string;
  description?: string | null;
  customElement?: string | null;
  canConfigure: boolean;
  categories: HubConfigurationCategoryDto[];
  values: Record<string, unknown>;
}

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

export type HubAuthConfigProvider = () => Promise<AuthConfig>;

async function hubFetch<T>(
  getConfig: HubAuthConfigProvider,
  path: string,
  init?: RequestInit,
): Promise<T> {
  const config = await getConfig();
  const base = config.base ?? "";
  const token = (await config.token()) ?? "";
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/hub/${path}`, {
    method: init?.method ?? "GET",
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "application/json",
      Authorization: `Bearer ${token}`,
      ...(init?.body ? { "Content-Type": "application/json" } : {}),
      ...(init?.headers ?? {}),
    },
    body: init?.body,
    signal: init?.signal,
  });

  if (!response.ok) {
    const error = new Error(`UMBFY Hub request failed (${response.status})`) as Error & {
      status?: number;
    };
    error.status = response.status;
    throw error;
  }

  return (await response.json()) as T;
}

export function fetchHubPackages(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubPackagesResponseDto> {
  return hubFetch<HubPackagesResponseDto>(getConfig, "packages", { signal });
}

export function fetchHubPackage(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  signal?: AbortSignal,
): Promise<HubPackageDto> {
  const encoded = encodeURIComponent(packageId);
  return hubFetch<HubPackageDto>(getConfig, `packages/${encoded}`, { signal });
}

export function fetchHubSummary(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubSummaryDto> {
  return hubFetch<HubSummaryDto>(getConfig, "summary", { signal });
}

export function fetchHubConfigurationList(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubConfigurationListDto> {
  return hubFetch<HubConfigurationListDto>(getConfig, "configuration", { signal });
}

export function fetchHubConfiguration(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  signal?: AbortSignal,
): Promise<HubConfigurationDetailDto> {
  const encoded = encodeURIComponent(packageId);
  return hubFetch<HubConfigurationDetailDto>(getConfig, `configuration/${encoded}`, { signal });
}

export function saveHubConfiguration(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  values: Record<string, unknown>,
  signal?: AbortSignal,
): Promise<HubConfigurationDetailDto> {
  const encoded = encodeURIComponent(packageId);
  return hubFetch<HubConfigurationDetailDto>(getConfig, `configuration/${encoded}`, {
    method: "PUT",
    body: JSON.stringify({ values }),
    signal,
  });
}

/** ASP.NET Core default JSON uses camelCase; tolerate PascalCase in tests/mocks. */
export function normalizePackage(raw: Record<string, unknown>): HubPackageDto {
  return {
    id: String(raw.id ?? raw.Id ?? ""),
    name: String(raw.name ?? raw.Name ?? ""),
    description: String(raw.description ?? raw.Description ?? ""),
    version: String(raw.version ?? raw.Version ?? ""),
    icon: (raw.icon ?? raw.Icon ?? null) as string | null,
    documentationUrl: (raw.documentationUrl ?? raw.DocumentationUrl ?? null) as string | null,
    status: String(raw.status ?? raw.Status ?? "Active"),
    capabilities: (raw.capabilities ?? raw.Capabilities ?? []) as string[],
  };
}
