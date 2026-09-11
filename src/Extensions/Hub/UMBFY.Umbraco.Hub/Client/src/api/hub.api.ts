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

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

export type HubAuthConfigProvider = () => Promise<AuthConfig>;

async function hubFetch<T>(
  getConfig: HubAuthConfigProvider,
  path: string,
  signal?: AbortSignal,
): Promise<T> {
  const config = await getConfig();
  const base = config.base ?? "";
  const token = (await config.token()) ?? "";
  const response = await fetch(`${base}/umbraco/management/api/v1/umbfy/hub/${path}`, {
    method: "GET",
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "application/json",
      Authorization: `Bearer ${token}`,
    },
    signal,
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
  return hubFetch<HubPackagesResponseDto>(getConfig, "packages", signal);
}

export function fetchHubPackage(
  getConfig: HubAuthConfigProvider,
  packageId: string,
  signal?: AbortSignal,
): Promise<HubPackageDto> {
  const encoded = encodeURIComponent(packageId);
  return hubFetch<HubPackageDto>(getConfig, `packages/${encoded}`, signal);
}

export function fetchHubSummary(
  getConfig: HubAuthConfigProvider,
  signal?: AbortSignal,
): Promise<HubSummaryDto> {
  return hubFetch<HubSummaryDto>(getConfig, "summary", signal);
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
