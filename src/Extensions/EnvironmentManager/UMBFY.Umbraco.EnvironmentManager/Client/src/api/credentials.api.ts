export type CredentialMetadataDto = {
  environmentId: string;
  credentialReference: string;
  authenticationType: string;
  createdUtc: string;
  lastUsedUtc?: string | null;
  revoked: boolean;
  scopes: string[];
};

export type CredentialRotationDto = {
  plaintextSecret: string;
  credentialReference: string;
  scopes: string[];
  createdUtc: string;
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

export async function listCredentials(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<CredentialMetadataDto[]> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/environments/${environmentId}/credentials`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`List credentials failed (${response.status})`);
  }
  return (await response.json()) as CredentialMetadataDto[];
}

export async function rotateCredential(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<CredentialRotationDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/environments/${environmentId}/credentials/rotate`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    const text = await response.text();
    throw new Error(`Rotate credential failed (${response.status}): ${text}`);
  }
  return (await response.json()) as CredentialRotationDto;
}

export async function revokeCredential(
  getConfig: () => Promise<OpenApiConfig>,
  environmentId: string,
  signal?: AbortSignal,
): Promise<void> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/environments/${environmentId}/credentials/revoke`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok && response.status !== 204) {
    const text = await response.text();
    throw new Error(`Revoke credential failed (${response.status}): ${text}`);
  }
}

export async function generateLocalCredential(
  getConfig: () => Promise<OpenApiConfig>,
  allowDeployments: boolean,
  signal?: AbortSignal,
): Promise<CredentialRotationDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/local/credentials/generate?allowDeployments=${allowDeployments}`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    const text = await response.text();
    throw new Error(`Generate local credential failed (${response.status}): ${text}`);
  }
  return (await response.json()) as CredentialRotationDto;
}
