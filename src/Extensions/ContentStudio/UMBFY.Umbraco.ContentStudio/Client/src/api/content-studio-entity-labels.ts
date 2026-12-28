import type { ContentStudioAuthConfig } from "./content-studio-http.js";

export type ContentStudioEntityLabel = {
  name: string;
  path?: string;
};

type GetConfig = () => Promise<ContentStudioAuthConfig>;

type VariantLike = { name?: string | null; culture?: string | null };

type ItemLike = {
  id?: string;
  name?: string | null;
  variants?: VariantLike[];
  urls?: Array<{ culture?: string | null; url?: string | null }>;
};

function shortGuid(id: string): string {
  const cleaned = id.replace(/[{}]/g, "").trim();
  return cleaned.length >= 8 ? cleaned.slice(0, 8) : cleaned || id;
}

function pickName(item: ItemLike, fallbackId: string): string {
  if (typeof item.name === "string" && item.name.trim()) return item.name.trim();
  const variantName = item.variants?.find((v) => typeof v.name === "string" && v.name.trim())?.name;
  if (variantName?.trim()) return variantName.trim();
  return shortGuid(fallbackId);
}

function pickPath(item: ItemLike): string | undefined {
  const url = item.urls?.find((u) => typeof u.url === "string" && u.url.trim())?.url?.trim();
  return url || undefined;
}

async function authorizedGet(
  path: string,
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<Response> {
  const config = await getConfig();
  const headers: Record<string, string> = { Accept: "application/json" };
  const token = await config.token();
  if (token) headers.Authorization = `Bearer ${token}`;
  return fetchImpl(`${config.base ?? ""}${path}`, {
    method: "GET",
    credentials: config.credentials ?? "include",
    headers,
    signal,
  });
}

function buildItemQuery(ids: string[]): string {
  return ids.map((id) => `id=${encodeURIComponent(id)}`).join("&");
}

function fallbackMap(ids: string[]): Record<string, ContentStudioEntityLabel> {
  const map: Record<string, ContentStudioEntityLabel> = {};
  for (const id of ids) {
    map[id] = { name: shortGuid(id) };
  }
  return map;
}

function applyItems(
  map: Record<string, ContentStudioEntityLabel>,
  items: ItemLike[],
): void {
  for (const item of items) {
    const id = typeof item.id === "string" ? item.id : undefined;
    if (!id) continue;
    map[id] = {
      name: pickName(item, id),
      path: pickPath(item),
    };
  }
}

async function resolveViaItemEndpoint(
  resource: "document" | "media",
  unique: string[],
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<ItemLike[] | undefined> {
  // Umbraco 15+ item controllers: /item/{resource}?id=
  // Legacy (pre-15 style) kept as secondary: /{resource}/item?id=
  const candidates = [
    `/umbraco/management/api/v1/item/${resource}?${buildItemQuery(unique)}`,
    `/umbraco/management/api/v1/${resource}/item?${buildItemQuery(unique)}`,
  ];

  for (const path of candidates) {
    try {
      const response = await authorizedGet(path, getConfig, signal, fetchImpl);
      if (!response.ok) continue;
      const payload = (await response.json()) as ItemLike[] | { items?: ItemLike[] };
      const items = Array.isArray(payload) ? payload : Array.isArray(payload.items) ? payload.items : [];
      if (items.length) return items;
    } catch {
      // Try next candidate.
    }
  }
  return undefined;
}

async function resolveViaEntityGet(
  resource: "document" | "media",
  unique: string[],
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<ItemLike[]> {
  const items: ItemLike[] = [];
  for (const id of unique) {
    try {
      const response = await authorizedGet(
        `/umbraco/management/api/v1/${resource}/${encodeURIComponent(id)}`,
        getConfig,
        signal,
        fetchImpl,
      );
      if (!response.ok) continue;
      const payload = (await response.json()) as ItemLike;
      items.push({ ...payload, id: payload.id ?? id });
    } catch {
      // Skip failed ids.
    }
  }
  return items;
}

async function resolveItems(
  resource: "document" | "media",
  ids: string[],
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<Record<string, ContentStudioEntityLabel>> {
  const unique = [...new Set(ids.map((id) => id.trim()).filter(Boolean))];
  if (!unique.length) return {};

  const map = fallbackMap(unique);
  try {
    const batched = await resolveViaItemEndpoint(resource, unique, getConfig, signal, fetchImpl);
    if (batched?.length) {
      applyItems(map, batched);
    }

    const unresolved = unique.filter((id) => map[id]?.name === shortGuid(id));
    if (unresolved.length) {
      const singles = await resolveViaEntityGet(resource, unresolved, getConfig, signal, fetchImpl);
      applyItems(map, singles);
    }
  } catch {
    // Fail soft — callers keep GUID short form (or richer fallbacks).
  }
  return map;
}

/** Resolve document display names via Management API item/entity endpoints. Fail soft to GUID short form. */
export function resolveDocumentLabels(
  ids: string[],
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<Record<string, ContentStudioEntityLabel>> {
  return resolveItems("document", ids, getConfig, signal, fetchImpl);
}

/** Resolve media display names via Management API item/entity endpoints. Fail soft to GUID short form. */
export function resolveMediaLabels(
  ids: string[],
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl?: typeof fetch,
): Promise<Record<string, ContentStudioEntityLabel>> {
  return resolveItems("media", ids, getConfig, signal, fetchImpl);
}

export function entityLabelOrShort(
  labels: Record<string, ContentStudioEntityLabel>,
  id: string,
): string {
  return labels[id]?.name ?? shortGuid(id);
}
