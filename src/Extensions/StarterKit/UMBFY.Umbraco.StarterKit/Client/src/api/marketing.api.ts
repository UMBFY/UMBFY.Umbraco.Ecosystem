import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

export interface MarketingProviderField {
  alias: string;
  label: string;
  help: string;
  required: boolean;
  inputType: string;
}

export interface MarketingProvider {
  id: string;
  name: string;
  listLabel: string;
  accent: string;
  help: string;
  doubleOptIn: "none" | "on-request" | "tool-settings";
  fields: MarketingProviderField[];
}

export interface MarketingConnection {
  name: string;
  displayName: string;
  provider: string;
  providerName: string;
  listLabel: string;
  usable: boolean;
  problem?: string | null;
  doubleOptIn: "none" | "on-request" | "tool-settings";
}

export interface MarketingList {
  id: string;
  name: string;
}

export interface MarketingListsResult {
  lists: MarketingList[];
  message?: string | null;
}

/** Stored value of the Newsletter editor (mirrors NewsletterTargetValue on the server). */
export interface NewsletterTarget {
  connection?: string | null;
  provider?: string | null;
  apiKey?: string | null;
  url?: string | null;
  portalId?: string | null;
  secret?: string | null;
  doubleOptInTemplateId?: string | null;
  listId?: string | null;
  listName?: string | null;
  doubleOptIn: boolean;
  tags?: string[] | null;
}

export function fetchMarketingProviders(getConfig: StarterKitAuthConfigProvider): Promise<MarketingProvider[]> {
  return starterKitFetch<MarketingProvider[]>(getConfig, "marketing/providers");
}

export function fetchMarketingConnections(getConfig: StarterKitAuthConfigProvider): Promise<MarketingConnection[]> {
  return starterKitFetch<MarketingConnection[]>(getConfig, "marketing/connections");
}

export function fetchMarketingLists(getConfig: StarterKitAuthConfigProvider, connection: string): Promise<MarketingListsResult> {
  return starterKitFetch<MarketingListsResult>(getConfig, `marketing/lists?connection=${encodeURIComponent(connection)}`);
}

export function probeMarketingLists(
  getConfig: StarterKitAuthConfigProvider,
  credentials: {
    provider: string;
    apiKey?: string | null;
    url?: string | null;
    portalId?: string | null;
    secret?: string | null;
    doubleOptInTemplateId?: string | null;
  },
): Promise<MarketingListsResult> {
  return starterKitFetch<MarketingListsResult>(getConfig, "marketing/lists", {
    method: "POST",
    body: JSON.stringify(credentials),
  });
}

/** Reads a stored value (object or JSON string); empty when nothing usable is stored. */
export function toNewsletterTarget(raw: unknown): NewsletterTarget {
  let value: unknown = raw;
  if (typeof raw === "string") {
    try {
      value = raw.trim() ? JSON.parse(raw) : null;
    } catch {
      value = null;
    }
  }

  const v = (value && typeof value === "object" && !Array.isArray(value) ? value : {}) as Partial<NewsletterTarget>;
  const str = (x: unknown) => (typeof x === "string" && x.length > 0 ? x : null);
  return {
    connection: str(v.connection),
    provider: str(v.provider),
    apiKey: str(v.apiKey),
    url: str(v.url),
    portalId: str(v.portalId),
    secret: str(v.secret),
    doubleOptInTemplateId: str(v.doubleOptInTemplateId),
    listId: str(v.listId),
    listName: str(v.listName),
    doubleOptIn: v.doubleOptIn !== false,
    tags: Array.isArray(v.tags) ? v.tags.filter((t): t is string => typeof t === "string") : null,
  };
}

/** "a, b ,, c" → ["a", "b", "c"] (max 10, 100 chars each, no duplicates). */
export function parseTags(text: string): string[] {
  const seen = new Set<string>();
  return text
    .split(",")
    .map((t) => t.trim())
    .filter((t) => t.length > 0 && t.length <= 100 && !seen.has(t.toLowerCase()) && seen.add(t.toLowerCase()))
    .slice(0, 10);
}

export function hasInlineCredentials(value: NewsletterTarget): boolean {
  return !!(value.provider && (value.apiKey || value.url || value.portalId));
}
