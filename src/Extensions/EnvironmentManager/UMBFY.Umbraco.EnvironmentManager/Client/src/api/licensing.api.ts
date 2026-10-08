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

export type LicenseStatusDto = {
  edition: string;
  activated: boolean;
  licenseId?: string | null;
  expiresUtc?: string | null;
  hubState: string;
  hubUsable: boolean;
  lastValidatedUtc?: string | null;
  connectivity: string;
  grantedCapabilities: string[];
  restrictedCapabilities: string[];
  signedLicenseError?: string | null;
  policyVersion: string;
  licensedSiteAllowance?: number | null;
  siteCountingModel: string;
  warnings: string[];
};

export async function fetchLicenseStatus(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<LicenseStatusDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/licensing/status`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`License status failed (${response.status})`);
  }
  return (await response.json()) as LicenseStatusDto;
}

export async function activateLicense(
  getConfig: () => Promise<OpenApiConfig>,
  envelopeJson: string,
  signal?: AbortSignal,
): Promise<{ succeeded: boolean; message: string; edition?: string | null }> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/licensing/activate`, {
    method: "POST",
    headers: await authHeaders(getConfig),
    body: JSON.stringify({ envelopeJson }),
    signal,
  });
  const body = await response.json();
  if (!response.ok) {
    throw new Error(body?.message ?? body?.detail ?? `Activation failed (${response.status})`);
  }
  return body;
}
