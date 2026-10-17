import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";
import { STARTER_KIT_API_BASE_PATH } from "../constants.js";

export interface ComponentGroup {
  id: string;
  name: string;
  description: string;
  icon: string;
  sortOrder: number;
  count: number;
}

export interface ComponentVariant {
  id: string;
  name: string;
  description: string;
}

export interface ComponentEntry {
  id: string;
  name: string;
  description: string;
  icon: string;
  registryCategory: string;
  playgroundGroup: string;
  keywords: string[];
  contentElementAlias: string;
  settingsElementAlias: string;
  viewFolder: string;
  defaultVariantId: string;
  renderingStrategy: string;
  variants: ComponentVariant[];
  capabilities: string[];
  requiredAssetDependencies: string[];
  validationStatus: string;
  previewAvailable: boolean;
  registered: boolean;
  notes?: string | null;
}

export interface ComponentCatalogResponse {
  groups: ComponentGroup[];
  items: ComponentEntry[];
  total: number;
  registeredCount: number;
  variantCount: number;
}

export async function fetchComponentCatalog(
  getConfig: StarterKitAuthConfigProvider,
  options?: { group?: string; q?: string; signal?: AbortSignal },
): Promise<ComponentCatalogResponse> {
  const params = new URLSearchParams();
  if (options?.group) params.set("group", options.group);
  if (options?.q) params.set("q", options.q);
  const qs = params.toString();
  return starterKitFetch<ComponentCatalogResponse>(
    getConfig,
    `components/catalog${qs ? `?${qs}` : ""}`,
    { signal: options?.signal },
  );
}

export async function fetchComponentEntry(
  getConfig: StarterKitAuthConfigProvider,
  componentId: string,
): Promise<ComponentEntry> {
  return starterKitFetch<ComponentEntry>(getConfig, `components/${encodeURIComponent(componentId)}`);
}

/** Absolute management URL for HTML preview (use with Bearer fetch → blob/srcdoc). */
export async function fetchComponentPreviewHtml(
  getConfig: StarterKitAuthConfigProvider,
  componentId: string,
  variant?: string,
  themeId?: string,
  signal?: AbortSignal,
): Promise<string> {
  const config = await getConfig();
  const params = new URLSearchParams();
  if (variant) params.set("variant", variant);
  if (themeId) params.set("themeId", themeId);
  const qs = params.toString();
  const path = `components/${encodeURIComponent(componentId)}/preview${qs ? `?${qs}` : ""}`;
  const response = await fetch(`${config.base ?? ""}${STARTER_KIT_API_BASE_PATH}/${path}`, {
    method: "GET",
    credentials: config.credentials ?? "include",
    headers: {
      Accept: "text/html",
      Authorization: `Bearer ${(await config.token()) ?? ""}`,
    },
    signal,
  });
  if (!response.ok) {
    throw new Error(`Preview failed (${response.status})`);
  }
  return response.text();
}
