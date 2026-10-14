import { starterKitFetch, type StarterKitAuthConfigProvider } from "./starter-kit.api.js";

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
  listId?: string | null;
  listName?: string | null;
  doubleOptIn: boolean;
  tags?: string[] | null;
}

export function fetchMarketingConnections(getConfig: StarterKitAuthConfigProvider): Promise<MarketingConnection[]> {
  return starterKitFetch<MarketingConnection[]>(getConfig, "marketing/connections");
}

export function fetchMarketingLists(getConfig: StarterKitAuthConfigProvider, connection: string): Promise<MarketingListsResult> {
  return starterKitFetch<MarketingListsResult>(getConfig, `marketing/lists?connection=${encodeURIComponent(connection)}`);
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
  return {
    connection: typeof v.connection === "string" ? v.connection : null,
    listId: typeof v.listId === "string" ? v.listId : null,
    listName: typeof v.listName === "string" ? v.listName : null,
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
