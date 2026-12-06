import { describe, expect, it } from "vitest";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import {
  DestinationRequestGate,
  commitKnowledgeLoadResults,
  documentAiStudioHref,
  documentHealthHref,
  documentWorkspaceViewHref,
  filterKnowledgeInventoryForStudioScope,
  filterKnowledgeSourcesForStudioScope,
  isSharedProfileKnowledgeSource,
  isWebsiteSharedKnowledgeSource,
  resolveCultureSelectionState,
  resolveDocumentWorkspaceVariant,
  studioCultureFilterFromSelection,
  studioCultureListQuery,
} from "./studio-destination.shared.js";

function delay<T>(ms: number, value: T, signal?: AbortSignal): Promise<T> {
  return new Promise((resolve, reject) => {
    if (signal?.aborted) {
      reject(new DOMException("Aborted", "AbortError"));
      return;
    }
    const timer = setTimeout(() => resolve(value), ms);
    signal?.addEventListener(
      "abort",
      () => {
        clearTimeout(timer);
        reject(new DOMException("Aborted", "AbortError"));
      },
      { once: true },
    );
  });
}

function source(
  partial: Partial<KnowledgeSourceView> & Pick<KnowledgeSourceView, "id" | "siteRootKey">,
): KnowledgeSourceView {
  return {
    id: partial.id,
    profileId: partial.profileId ?? "p1",
    sourceKind: partial.sourceKind ?? "Manual",
    siteRootKey: partial.siteRootKey,
    culture: partial.culture ?? "",
    displayLabel: partial.displayLabel ?? partial.id,
    contentKey: partial.contentKey ?? null,
    revision: partial.revision ?? 1,
    createdUtc: partial.createdUtc ?? "2026-01-01T00:00:00Z",
    createdBy: partial.createdBy ?? "tests",
    updatedUtc: partial.updatedUtc ?? "2026-01-01T00:00:00Z",
    updatedBy: partial.updatedBy ?? "tests",
  } as KnowledgeSourceView;
}

describe("resolveDocumentWorkspaceVariant", () => {
  it("uses invariant when the document has no cultures", () => {
    expect(resolveDocumentWorkspaceVariant({ contentKey: "a", availableCultures: [] })).toEqual({
      kind: "invariant",
    });
    expect(
      resolveDocumentWorkspaceVariant({ contentKey: "a", availableCultures: null, selectedCulture: "en-US" }),
    ).toEqual({ kind: "invariant" });
  });

  it("uses English when authorized and available", () => {
    expect(
      resolveDocumentWorkspaceVariant({
        contentKey: "a",
        availableCultures: ["en-US", "ar-SA"],
        selectedCulture: "en-US",
      }),
    ).toEqual({ kind: "culture", culture: "en-US" });
  });

  it("uses Arabic when authorized and available", () => {
    expect(
      resolveDocumentWorkspaceVariant({
        contentKey: "a",
        availableCultures: ["en-US", "ar-SA"],
        selectedCulture: "ar-SA",
      }),
    ).toEqual({ kind: "culture", culture: "ar-SA" });
  });

  it("rejects unauthorized culture without falling back", () => {
    expect(
      resolveDocumentWorkspaceVariant({
        contentKey: "a",
        availableCultures: ["en-US"],
        selectedCulture: "ar-SA",
      }),
    ).toEqual({ kind: "unauthorized", requested: "ar-SA", available: ["en-US"] });
  });

  it("fails closed when culture selection is unresolved (no silent first-culture fallback)", () => {
    expect(
      resolveDocumentWorkspaceVariant({
        contentKey: "a",
        availableCultures: ["en-US", "ar-SA"],
        selectedCulture: undefined,
        cultureSelection: "unresolved",
      }),
    ).toEqual({ kind: "unauthorized", requested: "", available: ["en-US", "ar-SA"] });
    expect(
      resolveDocumentWorkspaceVariant({
        contentKey: "a",
        availableCultures: ["en-US", "ar-SA"],
        selectedCulture: undefined,
        cultureSelection: "invariant",
      }),
    ).toEqual({ kind: "unauthorized", requested: "", available: ["en-US", "ar-SA"] });
  });
});

describe("resolveCultureSelectionState", () => {
  it("distinguishes failed discovery from explicit invariant", () => {
    expect(resolveCultureSelectionState({ culturesFailed: true, cultures: [], selectedCulture: "en-US" })).toBe(
      "unresolved",
    );
    expect(resolveCultureSelectionState({ culturesFailed: false, cultures: [], selectedCulture: undefined })).toBe(
      "invariant",
    );
    expect(
      resolveCultureSelectionState({ culturesFailed: false, cultures: [{ isoCode: "en-US" }], selectedCulture: "en-US" }),
    ).toBe("resolved");
    expect(
      resolveCultureSelectionState({ culturesFailed: false, cultures: [{ isoCode: "en-US" }], selectedCulture: "" }),
    ).toBe("unresolved");
  });
});

describe("document workspace hrefs", () => {
  it("builds invariant Health and AI Studio routes", () => {
    expect(documentHealthHref("doc-1", [], "en-US")).toBe(
      "/umbraco/section/content/workspace/document/edit/doc-1/invariant/view/content-studio-health",
    );
    expect(documentAiStudioHref("doc-1", [], undefined)).toBe(
      "/umbraco/section/content/workspace/document/edit/doc-1/invariant/view/content-studio-ai-studio",
    );
  });

  it("builds culture-specific routes for English and Arabic", () => {
    expect(documentHealthHref("doc-1", ["en-US", "ar-SA"], "en-US")).toContain("/en-US/view/content-studio-health");
    expect(documentAiStudioHref("doc-1", ["en-US", "ar-SA"], "ar-SA")).toContain(
      "/ar-SA/view/content-studio-ai-studio",
    );
  });

  it("returns undefined for unauthorized culture links", () => {
    expect(documentHealthHref("doc-1", ["en-US"], "ar-SA")).toBeUndefined();
    expect(documentAiStudioHref("doc-1", ["en-US"], "da-DK")).toBeUndefined();
    expect(documentHealthHref("doc-1", ["en-US", "ar-SA"], undefined, "unresolved")).toBeUndefined();
  });

  it("keeps trailing view aliases intact", () => {
    expect(
      documentWorkspaceViewHref("doc-1", "content-studio-health", { kind: "culture", culture: "en-GB" }),
    ).toBe("/umbraco/section/content/workspace/document/edit/doc-1/en-GB/view/content-studio-health");
  });
});

describe("DestinationRequestGate", () => {
  it("only the latest request may apply results after delayed responses", async () => {
    const gate = new DestinationRequestGate();
    const applied: string[] = [];

    const first = gate.begin();
    const firstPending = delay(40, "stale", first.signal).then((value) => {
      if (first.isCurrent()) applied.push(value);
      return value;
    });

    const second = gate.begin();
    const secondPending = delay(10, "fresh", second.signal).then((value) => {
      if (second.isCurrent()) applied.push(value);
      return value;
    });

    await expect(firstPending).rejects.toThrow();
    await expect(secondPending).resolves.toBe("fresh");
    expect(applied).toEqual(["fresh"]);
    expect(second.isCurrent()).toBe(true);
    expect(first.isCurrent()).toBe(false);
  });

  it("protects search, filter, pagination and retry from out-of-order completions", async () => {
    const gate = new DestinationRequestGate();
    const applied: Array<{ kind: string; page: number }> = [];

    const search = gate.begin();
    const searchPending = delay(50, { kind: "search", page: 0 }, search.signal).then((value) => {
      if (search.isCurrent()) applied.push(value);
    });

    const page2 = gate.begin();
    const pagePending = delay(30, { kind: "pagination", page: 2 }, page2.signal).then((value) => {
      if (page2.isCurrent()) applied.push(value);
    });

    const retry = gate.begin();
    const retryPending = delay(5, { kind: "retry", page: 2 }, retry.signal).then((value) => {
      if (retry.isCurrent()) applied.push(value);
    });

    await Promise.allSettled([searchPending, pagePending, retryPending]);
    expect(applied).toEqual([{ kind: "retry", page: 2 }]);
    expect(retry.isCurrent()).toBe(true);
    expect(search.isCurrent()).toBe(false);
    expect(page2.isCurrent()).toBe(false);
  });

  it("aborts when the shared Studio scope signal aborts", async () => {
    const scope = new AbortController();
    const gate = new DestinationRequestGate();
    const req = gate.begin(scope.signal);
    const pending = delay(50, "x", req.signal);
    scope.abort();
    await expect(pending).rejects.toThrow();
    expect(req.isCurrent()).toBe(false);
  });
});

describe("filterKnowledgeSourcesForStudioScope", () => {
  const rows = [
    source({ id: "s1", siteRootKey: "site-a", culture: "en-US", displayLabel: "A EN" }),
    source({ id: "s2", siteRootKey: "site-a", culture: "ar-SA", displayLabel: "A AR" }),
    source({ id: "s3", siteRootKey: "site-a", culture: "", displayLabel: "A website-shared" }),
    source({ id: "s4", siteRootKey: "site-b", culture: "en-US", displayLabel: "B EN" }),
    source({ id: "s5", siteRootKey: "", culture: "", displayLabel: "Profile shared" }),
    source({ id: "s6", siteRootKey: "", culture: "en-US", displayLabel: "Profile EN" }),
  ];

  it("keeps selected website + culture, website-shared, and profile-shared rows", () => {
    expect(filterKnowledgeSourcesForStudioScope(rows, "site-a", "en-US").map((s) => s.id)).toEqual([
      "s1",
      "s3",
      "s5",
      "s6",
    ]);
    expect(filterKnowledgeSourcesForStudioScope(rows, "site-a", "ar-SA").map((s) => s.id)).toEqual([
      "s2",
      "s3",
      "s5",
    ]);
  });

  it("never leaks another website for a shared business profile", () => {
    expect(filterKnowledgeSourcesForStudioScope(rows, "site-b", "en-US").map((s) => s.id)).toEqual([
      "s4",
      "s5",
      "s6",
    ]);
    expect(filterKnowledgeSourcesForStudioScope(rows, "site-b", "en-US").some((s) => s.siteRootKey === "site-a")).toBe(
      false,
    );
  });

  it("distinguishes profile-shared from website-shared knowledge", () => {
    expect(isWebsiteSharedKnowledgeSource(rows[2]!)).toBe(true);
    expect(isSharedProfileKnowledgeSource(rows[2]!)).toBe(false);
    expect(isWebsiteSharedKnowledgeSource(rows[4]!)).toBe(false);
    expect(isSharedProfileKnowledgeSource(rows[4]!)).toBe(true);
    expect(isWebsiteSharedKnowledgeSource(rows[0]!)).toBe(false);
  });

  it("filters inventory items to the selected site/culture and allowed sources", () => {
    const items = [
      { id: "i1", sourceId: "s1", siteRootKey: "site-a", culture: "en-US" },
      { id: "i2", sourceId: "s4", siteRootKey: "site-b", culture: "en-US" },
      { id: "i3", sourceId: "s5", siteRootKey: "", culture: "" },
      { id: "i4", sourceId: "s2", siteRootKey: "site-a", culture: "ar-SA" },
    ];
    const allowed = new Set(["s1", "s3", "s5", "s6"]);
    expect(
      filterKnowledgeInventoryForStudioScope(items, "site-a", "en-US", allowed).map((i) => i.id),
    ).toEqual(["i1", "i3"]);
  });

  it("fails closed when website discovery is missing (no silent unscoped inventory)", () => {
    expect(filterKnowledgeSourcesForStudioScope(rows, "", "en-US")).toEqual([]);
    expect(filterKnowledgeInventoryForStudioScope([{ id: "i1", siteRootKey: "site-a", culture: "en-US" }], "", "en-US")).toEqual(
      [],
    );
  });

  it("fails closed when culture selection is unresolved (does not broaden to all cultures)", () => {
    expect(
      filterKnowledgeSourcesForStudioScope(rows, "site-a", undefined, { kind: "unresolved" }).map((s) => s.id),
    ).toEqual([]);
    expect(
      filterKnowledgeSourcesForStudioScope(rows, "site-a", undefined, { kind: "invariant" }).map((s) => s.id),
    ).toEqual(["s3", "s5"]);
    expect(studioCultureFilterFromSelection("unresolved")).toEqual({ kind: "unresolved" });
    expect(studioCultureFilterFromSelection("invariant")).toEqual({ kind: "invariant" });
  });
});

describe("studioCultureListQuery", () => {
  it("maps invariant to cultureScoped alone", () => {
    expect(studioCultureListQuery({ kind: "invariant" })).toEqual({ cultureScoped: true });
  });

  it("maps selected culture to culture + cultureScoped", () => {
    expect(studioCultureListQuery({ kind: "culture", culture: "en-US" })).toEqual({
      culture: "en-US",
      cultureScoped: true,
    });
  });

  it("omits params for unscoped and unresolved callers", () => {
    expect(studioCultureListQuery({ kind: "unscoped" })).toEqual({});
    expect(studioCultureListQuery({ kind: "unresolved" })).toEqual({});
  });
});

describe("commitKnowledgeLoadResults", () => {
  it("commits only when the request remains current for both completion orders", async () => {
    const gate = new DestinationRequestGate();
    const applied: Array<{ sources: string; inventory: string }> = [];

    const sourcesFirst = gate.begin();
    const sourcesSlow = delay(40, ["stale-sources"], sourcesFirst.signal);
    const inventoryFast = delay(5, { items: ["stale-inv"] }, sourcesFirst.signal);

    // Newer request starts before either resolves.
    const fresh = gate.begin();
    const freshSources = delay(10, ["fresh-sources"], fresh.signal);
    const freshInventory = delay(20, { items: ["fresh-inv"] }, fresh.signal);

    await expect(sourcesSlow).rejects.toThrow();
    await expect(inventoryFast).rejects.toThrow();

    const [sources, inventory] = await Promise.all([freshSources, freshInventory]);
    const committed = commitKnowledgeLoadResults({
      isCurrent: () => fresh.isCurrent(),
      sources,
      inventory,
      apply: (s, i) => applied.push({ sources: s.join(","), inventory: i.items.join(",") }),
    });
    expect(committed).toBe(true);
    expect(applied).toEqual([{ sources: "fresh-sources", inventory: "fresh-inv" }]);

    // Inventory-first completion order under a later gate.
    const next = gate.begin();
    const invThenSources = Promise.all([
      delay(5, { items: ["page"] }, next.signal),
      delay(15, ["src"], next.signal),
    ]).then(([inv, src]) =>
      commitKnowledgeLoadResults({
        isCurrent: () => next.isCurrent(),
        sources: src,
        inventory: inv,
        apply: (s, i) => applied.push({ sources: s.join(","), inventory: i.items.join(",") }),
      }),
    );
    await expect(invThenSources).resolves.toBe(true);
    expect(applied.at(-1)).toEqual({ sources: "src", inventory: "page" });
  });
});

describe("website and culture switching scope keys", () => {
  it("changes when website or culture changes so destinations abandon stale UI", async () => {
    const { studioScopeKey } = await import("./studio-destination.shared.js");
    const base = {
      generation: 1,
      selectedSiteRootKey: "site-a",
      selectedCulture: "en-US",
    };
    expect(studioScopeKey(base as never)).toBe("1|site-a|en-US");
    expect(studioScopeKey({ ...base, selectedSiteRootKey: "site-b" } as never)).toBe("1|site-b|en-US");
    expect(studioScopeKey({ ...base, selectedCulture: "ar-SA" } as never)).toBe("1|site-a|ar-SA");
    expect(studioScopeKey({ ...base, generation: 2 } as never)).toBe("2|site-a|en-US");
    expect(studioScopeKey(undefined)).toBe("");
  });
});
