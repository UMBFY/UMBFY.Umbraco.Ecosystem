import { STARTER_KIT_API_BASE_PATH } from "../constants.js";

export interface StarterKitThemeSummary {
  id: string;
  name: string;
  version: string;
  category: string;
  description: string;
  isBuiltIn: boolean;
  parentThemeId?: string | null;
  availableColorSchemes: string[];
  defaultColorScheme: string;
}

export interface StarterKitThemeListResponse {
  items: StarterKitThemeSummary[];
  permissions?: {
    canRead: boolean;
    canEditDraft: boolean;
    canPublish: boolean;
    canActivate: boolean;
    canRollback: boolean;
  };
}

export interface StarterKitPropertyEditorItem {
  alias: string;
  name: string;
  group: string;
  icon: string;
  description: string;
}

export interface StarterKitPropertyEditorCatalogResponse {
  items: StarterKitPropertyEditorItem[];
}

type AuthConfig = {
  base?: string;
  token: () => Promise<string | undefined>;
  credentials?: RequestCredentials;
};

export type StarterKitAuthConfigProvider = () => Promise<AuthConfig>;

/** Built-in neutral fallback when the themes API is unavailable. */
export const NEUTRAL_THEME_FALLBACK: StarterKitThemeSummary = {
  id: "umbfy.theme.neutral",
  name: "Neutral",
  version: "1.0.0",
  category: "built-in",
  description: "Neutral default theme for foundation testing.",
  isBuiltIn: true,
  parentThemeId: null,
  availableColorSchemes: ["light", "dark", "system"],
  defaultColorScheme: "light",
};

export async function starterKitFetch<T>(
  getConfig: StarterKitAuthConfigProvider,
  path: string,
  init?: RequestInit,
): Promise<T> {
  const config = await getConfig();
  const base = config.base ?? "";
  const token = (await config.token()) ?? "";
  const response = await fetch(`${base}${STARTER_KIT_API_BASE_PATH}/${path}`, {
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
    const error = new Error(
      `UMBFY Starter Kit request failed (${response.status})`,
    ) as Error & { status?: number; body?: unknown };
    error.status = response.status;
    // Keep the server's explanation (e.g. { error: "..." }) so the UI can show the real reason.
    try {
      error.body = await response.json();
    } catch {
      error.body = undefined;
    }
    throw error;
  }

  if (response.status === 204) {
    return undefined as T;
  }

  const text = await response.text();
  if (!text) {
    return undefined as T;
  }

  return JSON.parse(text) as T;
}

/** The server's own error message from a failed request, if it sent one. */
export function serverErrorMessage(error: unknown): string | undefined {
  const body = (error as { body?: unknown })?.body;
  if (body && typeof body === "object") {
    const record = body as Record<string, unknown>;
    for (const key of ["error", "Error", "detail", "title"]) {
      const value = record[key];
      if (typeof value === "string" && value.trim()) return value.trim();
    }
  }
  return undefined;
}

/** Authenticated request returning the raw response (text, SVG, CSV downloads). */
export async function starterKitFetchRaw(
  getConfig: StarterKitAuthConfigProvider,
  path: string,
  init?: RequestInit,
): Promise<Response> {
  const config = await getConfig();
  const token = (await config.token()) ?? "";
  const response = await fetch(`${config.base ?? ""}${STARTER_KIT_API_BASE_PATH}/${path}`, {
    method: init?.method ?? "GET",
    credentials: config.credentials ?? "include",
    headers: { Authorization: `Bearer ${token}`, ...(init?.headers ?? {}) },
    body: init?.body,
    signal: init?.signal,
  });
  if (!response.ok) {
    const error = new Error(`UMBFY Starter Kit request failed (${response.status})`) as Error & { status?: number };
    error.status = response.status;
    throw error;
  }
  return response;
}

function normalizeTheme(raw: Record<string, unknown>): StarterKitThemeSummary {
  return {
    id: String(raw.id ?? raw.Id ?? ""),
    name: String(raw.name ?? raw.Name ?? ""),
    version: String(raw.version ?? raw.Version ?? ""),
    category: String(raw.category ?? raw.Category ?? ""),
    description: String(raw.description ?? raw.Description ?? ""),
    isBuiltIn: Boolean(raw.isBuiltIn ?? raw.IsBuiltIn ?? false),
    parentThemeId: (raw.parentThemeId ?? raw.ParentThemeId ?? null) as string | null,
    availableColorSchemes: (raw.availableColorSchemes ??
      raw.AvailableColorSchemes ??
      []) as string[],
    defaultColorScheme: String(
      raw.defaultColorScheme ?? raw.DefaultColorScheme ?? "light",
    ),
  };
}

export async function fetchThemes(
  getConfig: StarterKitAuthConfigProvider,
  signal?: AbortSignal,
): Promise<StarterKitThemeListResponse> {
  const raw = await starterKitFetch<Record<string, unknown>>(getConfig, "themes", {
    signal,
  });
  const itemsRaw = (raw.items ?? raw.Items ?? []) as Record<string, unknown>[];
  return {
    items: itemsRaw.map(normalizeTheme),
    permissions: (raw.permissions ?? raw.Permissions) as StarterKitThemeListResponse["permissions"],
  };
}

/**
 * Fetch themes with a graceful empty/error fallback to the neutral theme.
 */
export async function fetchThemesOrFallback(
  getConfig: StarterKitAuthConfigProvider,
  signal?: AbortSignal,
): Promise<StarterKitThemeSummary[]> {
  try {
    const result = await fetchThemes(getConfig, signal);
    if (result.items.length > 0) {
      return result.items;
    }
  } catch {
    // fall through
  }
  return [NEUTRAL_THEME_FALLBACK];
}

export function fetchPropertyEditorCatalog(
  getConfig: StarterKitAuthConfigProvider,
  signal?: AbortSignal,
): Promise<StarterKitPropertyEditorCatalogResponse> {
  return starterKitFetch<StarterKitPropertyEditorCatalogResponse>(
    getConfig,
    "property-editors",
    { signal },
  );
}
