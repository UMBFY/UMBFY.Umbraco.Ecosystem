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
import type { RuntimeRuleSetResponseModel } from "./wire-types.js";
import type { PropertyRule } from "../evaluation/types.js";

/** How long a fetched rule set is reused. Short: a rule change should show up promptly. */
const CACHE_TTL_MS = 30_000;

/**
 * A content type's rules together with the property editor of each of its properties, keyed
 * by property key. Emptiness semantics depend on the editor, and the client has no other
 * source for it.
 */
export interface RuntimeRuleSet {
  readonly rules: readonly PropertyRule[];
  readonly editorAliases: ReadonlyMap<string, string>;
}

const EMPTY_SET: RuntimeRuleSet = { rules: [], editorAliases: new Map() };

interface CacheEntry {
  readonly fetchedAt: number;
  readonly ruleSet: Promise<RuntimeRuleSet>;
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
): Promise<RuntimeRuleSet> {
  const now = Date.now();
  const cached = cache.get(contentTypeKey);

  if (cached !== undefined && now - cached.fetchedAt < CACHE_TTL_MS) {
    return cached.ruleSet;
  }

  const ruleSet = (async (): Promise<RuntimeRuleSet> => {
    try {
      const response = await requestJson<RuntimeRuleSetResponseModel>(
        configuration,
        `runtime/${encodeURIComponent(contentTypeKey)}`,
        { signal: options.signal },
      );

      const editorAliases = new Map<string, string>();
      for (const property of response?.properties ?? []) {
        if (property.propertyKey !== undefined && property.editorAlias !== undefined) {
          editorAliases.set(property.propertyKey.toLowerCase(), property.editorAlias);
        }
      }

      return { rules: mapRules(response?.items ?? []), editorAliases };
    } catch (error) {
      // Drop the failed entry so the next workspace retries rather than caching the
      // failure for the whole TTL.
      cache.delete(contentTypeKey);
      options.onError?.(error);
      return EMPTY_SET;
    }
  })();

  cache.set(contentTypeKey, { fetchedAt: now, ruleSet });
  return ruleSet;
}
