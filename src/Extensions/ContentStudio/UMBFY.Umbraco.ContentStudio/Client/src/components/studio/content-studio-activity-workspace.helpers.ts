import type { ProposalReviewKind } from "../../api/content-studio-proposals.api.js";
import { reviewKindTerm } from "./content-studio-proposals-workspace.helpers.js";
import type { ContentStudioAuthConfig, ContentStudioRequestErrorKind } from "../../api/content-studio-http.js";
import { fetchContentStudioInventoryItem } from "../../api/content-studio-intelligence.api.js";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";

export {
  formatRecordedUsage,
  isValidProposalId,
} from "./content-studio-ai-workspace.helpers.js";

/** Per-section Activity load outcome — never collapse failures into empty. */
export type ActivitySectionStatus =
  | { kind: "idle" }
  | { kind: "loading" }
  | { kind: "empty" }
  | { kind: "ready" }
  | { kind: "unauthorized" }
  | { kind: "forbidden" }
  | { kind: "unavailable" }
  | { kind: "failed" };

export function activitySectionFromError(kind: ContentStudioRequestErrorKind): ActivitySectionStatus {
  if (kind === "unauthorized") return { kind: "unauthorized" };
  if (kind === "forbidden") return { kind: "forbidden" };
  return { kind: "failed" };
}

export function activitySectionFromItems(count: number): ActivitySectionStatus {
  return count > 0 ? { kind: "ready" } : { kind: "empty" };
}

/** True when any section failed while others may still render. */
export function activityIsPartiallyAvailable(
  jobs: ActivitySectionStatus,
  knowledge: ActivitySectionStatus,
  discovery: ActivitySectionStatus,
): boolean {
  const statuses = [jobs, knowledge, discovery];
  const anyReady = statuses.some((s) => s.kind === "ready" || s.kind === "empty");
  const anyFailed = statuses.some(
    (s) =>
      s.kind === "failed" ||
      s.kind === "unauthorized" ||
      s.kind === "forbidden" ||
      s.kind === "unavailable",
  );
  return anyReady && anyFailed;
}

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

  snapshot(): Record<string, string> {
    return Object.fromEntries(this.#names.entries());
  }

  async resolveMissing(
    contentKeys: Iterable<string>,
    getConfig: () => Promise<ContentStudioAuthConfig>,
    culture: string | undefined,
    signal?: AbortSignal,
    isCurrent?: () => boolean,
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
            if (signal?.aborted || (isCurrent && !isCurrent())) return undefined;
            this.#names.set(key, item.name);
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

export function jobTypeTerm(jobType: string): string {
  if (jobType === "business-discovery") return "contentStudio_proposalsKindDiscovery";
  // Pages, translations and pictures use one word for the job and for what it makes.
  return reviewKindTerm(jobType as ProposalReviewKind);
}
