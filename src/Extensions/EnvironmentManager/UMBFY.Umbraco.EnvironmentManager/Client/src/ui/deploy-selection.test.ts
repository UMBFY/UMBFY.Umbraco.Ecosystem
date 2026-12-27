import { describe, expect, it } from "vitest";
import type { ComparisonDifferenceDto } from "../api/comparisons.api.js";
import { defaultSelection, groupByKind, isDeployable } from "./deploy-selection.js";

const difference = (name: string, state: string, kind = "DocumentType"): ComparisonDifferenceDto => ({
  name,
  state,
  kind,
  stableKey: name,
  matchConfidence: "Key",
  fieldDifferences: [],
});

describe("deploy selection", () => {
  it("never ticks a delete, a conflict or an unknown by itself", () => {
    const all = ["Added", "Modified", "Removed", "Conflict", "Unknown"].map((state) => difference(state, state));
    expect([...defaultSelection(all)]).toEqual(["Added", "Modified"]);
    expect(all.filter(isDeployable).map((d) => d.name)).toEqual(["Added", "Modified", "Removed"]);
  });

  it("groups in the backoffice's order, with kinds it does not know last", () => {
    const groups = groupByKind([
      difference("x", "Added", "Something"),
      difference("t", "Added", "Template"),
      difference("b", "Added"),
      difference("a", "Added"),
    ]);
    expect(groups.map((g) => g.kind)).toEqual(["DocumentType", "Template", "Something"]);
    expect(groups[0].items.map((i) => i.name)).toEqual(["a", "b"]);
  });
});
