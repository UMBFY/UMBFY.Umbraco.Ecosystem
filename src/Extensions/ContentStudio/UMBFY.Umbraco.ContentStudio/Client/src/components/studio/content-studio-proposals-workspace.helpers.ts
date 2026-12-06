import type { StudioCultureFilter } from "./studio-destination.shared.js";

function cultureMatchesStudioFilter(
  itemCulture: string | null | undefined,
  filter: StudioCultureFilter,
): boolean {
  if (filter.kind === "unscoped") return true;
  if (filter.kind === "unresolved") return false;
  const normalized = (itemCulture ?? "").trim();
  if (filter.kind === "invariant") return !normalized;
  if (!normalized) return true;
  return normalized.toLowerCase() === filter.culture.toLowerCase();
}

export function filterProposalsByStudioCulture<T extends { culture?: string | null }>(
  items: readonly T[],
  filter: StudioCultureFilter,
): T[] {
  if (filter.kind === "unresolved") return [];
  return items.filter((item) => cultureMatchesStudioFilter(item.culture, filter));
}

export function proposalContentDisplayName(
  contentKey: string,
  nameByContentKey: ReadonlyMap<string, string>,
): string {
  const resolved = nameByContentKey.get(contentKey)?.trim();
  return resolved || contentKey;
}

export function filterContentProposalsBySearch<T extends { contentKey: string }>(
  items: readonly T[],
  search: string,
  nameByContentKey: ReadonlyMap<string, string>,
): T[] {
  const term = search.trim().toLowerCase();
  if (!term) return [...items];
  return items.filter((item) => {
    const name = proposalContentDisplayName(item.contentKey, nameByContentKey).toLowerCase();
    return name.includes(term) || item.contentKey.toLowerCase().includes(term);
  });
}

export async function resolveProposalContentNames(
  contentKeys: Iterable<string>,
  resolve: (contentKey: string) => Promise<string | undefined>,
): Promise<Map<string, string>> {
  const map = new Map<string, string>();
  const unique = [...new Set(contentKeys)].filter(Boolean);
  await Promise.all(
    unique.map(async (key) => {
      try {
        const name = await resolve(key);
        if (name?.trim()) map.set(key, name.trim());
      } catch {
        // Caller shows GUID fallback via proposalContentDisplayName.
      }
    }),
  );
  return map;
}

export function contentProposalStateTermKey(state: string): string | undefined {
  switch (state) {
    case "ReadyForReview":
      return "proposalStateReady";
    case "PartiallyAccepted":
      return "proposalStatePartial";
    case "Rejected":
      return "proposalStateRejected";
    case "Stale":
      return "proposalStateStale";
    case "Applied":
      return "proposalStateApplied";
    default:
      return undefined;
  }
}