export type PromotionRouteDto = {
  id: string;
  sourceEnvironmentId: string;
  targetEnvironmentId: string;
  isEnabled: boolean;
  createdUtc: string;
  createdBy?: string | null;
};

export type UpsertPromotionRouteBody = {
  sourceEnvironmentId: string;
  targetEnvironmentId: string;
  isEnabled?: boolean;
};

type OpenApiConfig = { base?: string; token: () => Promise<string | undefined> };

async function authHeaders(getConfig: () => Promise<OpenApiConfig>): Promise<HeadersInit> {
  const config = await getConfig();
  const token = await config.token();
  return {
    Accept: "application/json",
    "Content-Type": "application/json",
    ...(token ? { Authorization: `Bearer ${token}` } : {}),
  };
}

function baseUrl(getConfig: () => Promise<OpenApiConfig>): Promise<string> {
  return getConfig().then((c) => (c.base ?? "").replace(/\/$/, ""));
}

const apiRoot = (base: string) => `${base}/umbraco/management/api/v1.0/umbfy/environment-manager`;

export async function listPromotionRoutes(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<PromotionRouteDto[]> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/promotion-routes`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`List promotion routes failed (${response.status})`);
  }
  return (await response.json()) as PromotionRouteDto[];
}

export async function createPromotionRoute(
  getConfig: () => Promise<OpenApiConfig>,
  body: UpsertPromotionRouteBody,
  signal?: AbortSignal,
): Promise<PromotionRouteDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/promotion-routes`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify({
      sourceEnvironmentId: body.sourceEnvironmentId,
      targetEnvironmentId: body.targetEnvironmentId,
      isEnabled: body.isEnabled ?? true,
    }),
    signal,
  });
  if (!response.ok) {
    const text = await response.text();
    throw new Error(`Create promotion route failed (${response.status}): ${text}`);
  }
  return (await response.json()) as PromotionRouteDto;
}

export async function deletePromotionRoute(
  getConfig: () => Promise<OpenApiConfig>,
  id: string,
  signal?: AbortSignal,
): Promise<void> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/promotion-routes/${id}`, {
    method: "DELETE",
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok && response.status !== 204) {
    throw new Error(`Delete promotion route failed (${response.status})`);
  }
}
