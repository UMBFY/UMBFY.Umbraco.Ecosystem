export type DiagnosticCheckDto = {
  available: boolean;
  status: string;
  message?: string | null;
};

export type EnvironmentDiagnosticsDto = {
  environmentId: string;
  connection: DiagnosticCheckDto;
  authentication: DiagnosticCheckDto;
  identity: DiagnosticCheckDto;
  protocol: DiagnosticCheckDto;
  snapshot: DiagnosticCheckDto;
  promotion: DiagnosticCheckDto;
  verification: DiagnosticCheckDto;
  recovery: DiagnosticCheckDto;
  discoveredCapabilities: string[];
  localCapabilities: string[];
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

export async function fetchDiagnostics(
  getConfig: () => Promise<OpenApiConfig>,
  envId: string,
  signal?: AbortSignal,
): Promise<EnvironmentDiagnosticsDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/environments/${envId}/diagnostics`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`Fetch diagnostics failed (${response.status})`);
  }
  return (await response.json()) as EnvironmentDiagnosticsDto;
}

export const DIAGNOSTIC_CHECK_KEYS = [
  "connection",
  "authentication",
  "identity",
  "protocol",
  "snapshot",
  "promotion",
  "verification",
  "recovery",
] as const;

export type DiagnosticCheckKey = (typeof DIAGNOSTIC_CHECK_KEYS)[number];
