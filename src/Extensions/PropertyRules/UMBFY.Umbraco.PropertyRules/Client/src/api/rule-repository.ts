/**
 * Fetches rules for the content editor runtime, with a short-lived per-content-type cache.
 *
 * One editor can open many blocks of the same Element Type; each gets its own runtime
 * controller but they all need the same rule set, so the request is shared. The cache is
 * module-scoped and holds the in-flight promise as well as the result, so simultaneous
 * block renders make one request between them.
 */

import { mapRules } from "./rule-mapper.js";
import { requestJson, type UmbfyApiConfigurationProvider } from "./http.js";
import type { PropertyRuleListResponseModel } from "./wire-types.js";
import type { PropertyRule } from "../evaluation/types.js";

/** How long a fetched rule set is reused. Short: a rule change should show up promptly. */
const CACHE_TTL_MS = 30_000;

interface CacheEntry {
  readonly fetchedAt: number;
  readonly rules: Promise<readonly PropertyRule[]>;
}

const cache = new Map<string, CacheEntry>();

/**
 * Discards every cached rule set. Called when rules are edited in this browser tab, so the
 * editor does not have to wait out the TTL to see a change.
 */
export function invalidateRuleCache(contentTypeKey?: string): void {
  if (contentTypeKey === undefined) {
    cache.clear();
    return;
  }
  cache.delete(contentTypeKey);
}

/**
 * The enabled rules for one content type.
 *
 * A failure resolves to an empty list rather than rejecting: the rules are an editing
 * convenience, and an editor who cannot reach the endpoint should still be able to edit
 * content. The server re-checks every conditional requirement on publish, so failing open
 * here cannot let an invalid document through (ADR-0019 D7).
 */
export async function getRulesForContentType(
  configuration: UmbfyApiConfigurationProvider,
  contentTypeKey: string,
  options: { readonly signal?: AbortSignal; readonly onError?: (error: unknown) => void } = {},
): Promise<readonly PropertyRule[]> {
  const now = Date.now();
  const cached = cache.get(contentTypeKey);

  if (cached !== undefined && now - cached.fetchedAt < CACHE_TTL_MS) {
    return cached.rules;
  }

  const rules = (async (): Promise<readonly PropertyRule[]> => {
    try {
      const response = await requestJson<PropertyRuleListResponseModel>(
        configuration,
        `runtime/${encodeURIComponent(contentTypeKey)}`,
        { signal: options.signal },
      );

      return mapRules(response?.items ?? []);
    } catch (error) {
      // Drop the failed entry so the next workspace retries rather than caching the
      // failure for the whole TTL.
      cache.delete(contentTypeKey);
      options.onError?.(error);
      return [];
    }
  })();

  cache.set(contentTypeKey, { fetchedAt: now, rules });
  return rules;
}
