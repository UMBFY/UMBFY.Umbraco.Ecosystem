export const SETUP_STEPS = [
  "CurrentEnvironmentIdentified",
  "RemoteAccessConfigured",
  "RemoteRegistered",
  "ConnectionTested",
  "RoutesDefined",
  "InitialSnapshotCaptured",
  "Completed",
] as const;

export type SetupStepName = (typeof SETUP_STEPS)[number];

export type SetupStateDto = {
  completedSteps: string[];
  updatedUtc: string;
  completedUtc?: string | null;
  isIncomplete: boolean;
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

export async function getSetup(
  getConfig: () => Promise<OpenApiConfig>,
  signal?: AbortSignal,
): Promise<SetupStateDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/setup`, {
    headers: await authHeaders(getConfig),
    signal,
  });
  if (!response.ok) {
    throw new Error(`Fetch setup failed (${response.status})`);
  }
  return (await response.json()) as SetupStateDto;
}

export async function saveSetup(
  getConfig: () => Promise<OpenApiConfig>,
  completedSteps: string[],
  signal?: AbortSignal,
): Promise<SetupStateDto> {
  const base = await baseUrl(getConfig);
  const response = await fetch(`${apiRoot(base)}/setup`, {
    method: "PUT",
    headers: await authHeaders(getConfig),
    body: JSON.stringify({ completedSteps }),
    signal,
  });
  if (!response.ok) {
    const body = await response.text();
    throw new Error(`Save setup failed (${response.status}): ${body}`);
  }
  return (await response.json()) as SetupStateDto;
}

export function nextIncompleteStep(completedSteps: string[]): SetupStepName {
  for (const step of SETUP_STEPS) {
    if (!completedSteps.includes(step)) {
      return step;
    }
  }
  return "Completed";
}

export function withStepCompleted(completedSteps: string[], step: SetupStepName): string[] {
  const set = new Set(completedSteps);
  set.add(step);
  return SETUP_STEPS.filter((s) => set.has(s));
}
