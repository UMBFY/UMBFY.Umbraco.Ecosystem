export type EnvironmentDto = {
  id: string;
  name: string;
  type: string;
  endpoint?: string | null;
  isEnabled: boolean;
  isProduction: boolean;
  createdUtc: string;
  updatedUtc: string;
  createdBy?: string | null;
  updatedBy?: string | null;
};

export type EnvironmentListDto = {
  items: EnvironmentDto[];
  total: number;
};

export type EnvironmentSafetyDto = {
  remoteMutationEnabled: boolean;
  denialReason: string;
  pipeline: string;
};

type OpenApiConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

async function getJson<T>(
  getConfig: () => Promise<OpenApiConfig>,
  path: string,
  signal?: AbortSignal,
): Promise<T> {
  const config = await getConfig();
  const base = config.base ?? "";
  const token = (await config.token()) ?? "";
  const response = await fetch(`${base}${path}`, {
    method: "GET",
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "application/json",
      Authorization: `Bearer ${token}`,
    },
    signal,
  });

  if (!response.ok) {
    throw new Error(`Request failed: ${response.status}`);
  }

  return (await response.json()) as T;
}

const apiRoot = "/umbraco/management/api/v1.0/umbfy/environment-manager";

export function fetchEnvironments(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<EnvironmentListDto> {
  return getJson<EnvironmentListDto>(getConfig, `${apiRoot}/environments`, signal);
}

export function fetchSafetyStatus(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<EnvironmentSafetyDto> {
  return getJson<EnvironmentSafetyDto>(getConfig, `${apiRoot}/safety`, signal);
}
