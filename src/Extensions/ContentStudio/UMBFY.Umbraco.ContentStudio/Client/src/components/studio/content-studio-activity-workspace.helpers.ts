import type { ContentStudioAuthConfig } from "../../api/content-studio-http.js";
import { fetchContentStudioInventoryItem } from "../../api/content-studio-intelligence.api.js";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";

export {
  formatRecordedUsage,
  isValidProposalId,
} from "./content-studio-ai-workspace.helpers.js";

export class InventoryItemNameCache {
  #names = new Map<string, string>();
  #inFlight = new Map<string, Promise<string | undefined>>();

  clear(): void {
    this.#names.clear();
    this.#inFlight.clear();
  }

  peek(contentKey: string): string | undefined {
    const key = contentKey.trim();
    return key ? this.#names.get(key) : undefined;
  }

  async resolveMissing(
    contentKeys: Iterable<string>,
    getConfig: () => Promise<ContentStudioAuthConfig>,
    culture: string | undefined,
    signal?: AbortSignal,
  ): Promise<void> {
    const unique = new Set<string>();
    for (const raw of contentKeys) {
      const key = raw?.trim();
      if (!key || this.#names.has(key) || this.#inFlight.has(key)) continue;
      unique.add(key);
    }
    if (!unique.size) return;

    await Promise.all(
      [...unique].map(async (key) => {
        const promise = (async () => {
          try {
            const item = await fetchContentStudioInventoryItem(getConfig, key, culture, signal);
            if (!signal?.aborted) this.#names.set(key, item.name);
            return item.name;
          } catch {
            return undefined;
          } finally {
            this.#inFlight.delete(key);
          }
        })();
        this.#inFlight.set(key, promise);
        await promise;
      }),
    );
  }
}

/** Optional server fields when a source is linked to an in-flight extraction job. */
export function readOptionalKnowledgeExtractionJobId(source: KnowledgeSourceView): string | undefined {
  const ext = source as KnowledgeSourceView & {
    activeExtractionJobId?: string | null;
    extractionJobId?: string | null;
  };
  const id = ext.activeExtractionJobId ?? ext.extractionJobId;
  return id?.trim() || undefined;
}

export function formatUsageAmount(value: number | undefined): string {
  if (value == null || !Number.isFinite(value) || value <= 0) return "";
  return String(value);
}