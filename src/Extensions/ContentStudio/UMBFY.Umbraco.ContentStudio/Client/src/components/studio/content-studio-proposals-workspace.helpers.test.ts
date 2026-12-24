import { describe, expect, it } from "vitest";
import {
  filterContentProposalsBySearch,
  filterProposalsByStudioCulture,
  proposalContentDisplayName,
  resolveProposalContentNames,
  reviewKindTerm,
} from "./content-studio-proposals-workspace.helpers.js";

describe("content-studio-proposals-workspace.helpers", () => {
  it("filters proposals by studio culture", () => {
    const items = [
      { id: "1", culture: "en-US" },
      { id: "2", culture: "" },
      { id: "3", culture: "de-DE" },
    ];
    expect(filterProposalsByStudioCulture(items, { kind: "culture", culture: "en-US" })).toEqual([
      { id: "1", culture: "en-US" },
      { id: "2", culture: "" },
    ]);
    expect(filterProposalsByStudioCulture(items, { kind: "invariant" })).toEqual([{ id: "2", culture: "" }]);
    expect(filterProposalsByStudioCulture(items, { kind: "unresolved" })).toEqual([]);
  });

  it("resolves display names with GUID fallback", () => {
    const cache = new Map([["a", "Home"]]);
    expect(proposalContentDisplayName("a", cache)).toBe("Home");
    expect(proposalContentDisplayName("missing", cache)).toBe("missing");
  });

  it("filters content proposals by resolved name search", () => {
    const cache = new Map([
      ["k1", "About us"],
      ["k2", "Contact"],
    ]);
    const items = [
      { id: "1", contentKey: "k1" },
      { id: "2", contentKey: "k2" },
    ];
    expect(filterContentProposalsBySearch(items, "about", cache)).toEqual([{ id: "1", contentKey: "k1" }]);
    expect(filterContentProposalsBySearch(items, "", cache)).toHaveLength(2);
  });

  it("resolveProposalContentNames ignores resolve failures", async () => {
    const map = await resolveProposalContentNames(["a", "b"], async (key) => {
      if (key === "a") return "Alpha";
      throw new Error("denied");
    });
    expect(map.get("a")).toBe("Alpha");
    expect(map.has("b")).toBe(false);
  });
});

describe("reviewKindTerm", () => {
  it("names each kind of work, and treats an unknown kind as text", () => {
    expect(reviewKindTerm("page-content")).toBe("contentStudio_proposalKindPageContent");
    expect(reviewKindTerm(null)).toBe("contentStudio_proposalKindText");
    expect(reviewKindTerm("later" as never)).toBe("contentStudio_proposalKindText");
  });
});
