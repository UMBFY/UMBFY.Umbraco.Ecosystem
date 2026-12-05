import type { ContentStudioAuthConfig } from "./content-studio-http.js";
import { resolveDocumentLabels } from "./content-studio-entity-labels.js";

export type AuthorizedWebsiteRoot = {
  key: string;
  name: string;
  path?: string;
};

export type AuthorizedWebsiteRootsResult = {
  /** True when the Management API request failed (distinct from an empty install). */
  failed: boolean;
  websites: AuthorizedWebsiteRoot[];
};

type GetConfig = () => Promise<ContentStudioAuthConfig>;

type TreeItem = {
  id?: string;
  isTrashed?: boolean;
  noAccess?: boolean;
  variants?: Array<{ name?: string | null; culture?: string | null }>;
  name?: string | null;
};

type TreePayload = {
  total?: number;
  items?: TreeItem[];
};

function pickTreeName(item: TreeItem, fallbackId: string): string {
  if (typeof item.name === "string" && item.name.trim()) return item.name.trim();
  const variant = item.variants?.find((v) => typeof v.name === "string" && v.name.trim())?.name;
  if (variant?.trim()) return variant.trim();
  return fallbackId.slice(0, 8);
}

/**
 * Lists authorized content website roots via the native Management document tree root API.
 * Umbraco scopes the tree to the signed-in user's Browse permissions — do not add client-side
 * "all sites" discovery. Failures are reported separately from an empty installation.
 */
export async function fetchAuthorizedWebsiteRoots(
  getConfig: GetConfig,
  signal?: AbortSignal,
  fetchImpl: typeof fetch = fetch,
): Promise<AuthorizedWebsiteRootsResult> {
  try {
    const config = await getConfig();
    const headers: Record<string, string> = { Accept: "application/json" };
    const token = await config.token();
    if (token) headers.Authorization = `Bearer ${token}`;

    const response = await fetchImpl(
      `${config.base ?? ""}/umbraco/management/api/v1/tree/document/root?skip=0&take=100`,
      {
        method: "GET",
        credentials: config.credentials ?? "include",
        headers,
        signal,
      },
    );

    if (!response.ok) {
      return { failed: true, websites: [] };
    }

    const payload = (await response.json()) as TreePayload | TreeItem[];
    const rows = Array.isArray(payload) ? payload : Array.isArray(payload.items) ? payload.items : [];

    const candidates = rows
      .map((item) => {
        const key = typeof item.id === "string" ? item.id.trim() : "";
        if (!key || item.isTrashed || item.noAccess) return undefined;
        return {
          key,
          name: pickTreeName(item, key),
        } satisfies AuthorizedWebsiteRoot;
      })
      .filter((row): row is AuthorizedWebsiteRoot => !!row);

    if (candidates.length === 0) {
      return { failed: false, websites: [] };
    }

    const labels = await resolveDocumentLabels(
      candidates.map((c) => c.key),
      getConfig,
      signal,
      fetchImpl,
    ).catch(() => ({}) as Record<string, { name: string; path?: string }>);

    const websites = candidates.map((site) => {
      const label = labels[site.key];
      const resolvedName = label?.name?.trim();
      const looksLikeGuidStub = !resolvedName || /^[0-9a-f]{8}$/i.test(resolvedName);
      return {
        key: site.key,
        name: looksLikeGuidStub ? site.name : resolvedName,
        path: label?.path,
      };
    });

    return { failed: false, websites };
  } catch (error) {
    if (signal?.aborted) throw error;
    return { failed: true, websites: [] };
  }
}
