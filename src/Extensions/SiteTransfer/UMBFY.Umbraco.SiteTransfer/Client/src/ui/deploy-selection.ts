import type { ComparisonDifferenceDto } from "../api/comparisons.api.js";
import { KIND_ORDER } from "./kind-labels.js";

/** A conflict or an unknown difference cannot be deployed, so it cannot be ticked. */
export function isDeployable(difference: ComparisonDifferenceDto): boolean {
  return difference.state === "Added" || difference.state === "Modified" || difference.state === "Removed";
}

/** New and changed items start ticked. A delete never does: the target having more is not a reason to remove it. */
export function defaultSelection(differences: ComparisonDifferenceDto[]): Set<string> {
  return new Set(
    differences.filter((d) => d.state === "Added" || d.state === "Modified").map((d) => d.stableKey),
  );
}

export function groupByKind(
  differences: ComparisonDifferenceDto[],
): Array<{ kind: string; items: ComparisonDifferenceDto[] }> {
  const groups = new Map<string, ComparisonDifferenceDto[]>();
  for (const difference of differences) {
    const items = groups.get(difference.kind);
    if (items) items.push(difference);
    else groups.set(difference.kind, [difference]);
  }

  const rank = (kind: string) => {
    const index = KIND_ORDER.indexOf(kind);
    return index < 0 ? KIND_ORDER.length : index;
  };
  return [...groups]
    .sort(([a], [b]) => rank(a) - rank(b) || a.localeCompare(b))
    .map(([kind, items]) => ({ kind, items: items.sort((a, b) => a.name.localeCompare(b.name)) }));
}
