import { describe, expect, it } from "vitest";
import type { KnowledgeSourceView } from "../../api/content-studio-business-profiles.api.js";
import {
  DestinationRequestGate,
  documentAiStudioHref,
  documentHealthHref,
  documentWorkspaceViewHref,
  filterKnowledgeSourcesForStudioScope,
  isWebsiteSharedKnowledgeSource,
  resolveDocumentWorkspaceVariant,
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
    source({ id: "s3", siteRootKey: "site-a", culture: "", displayLabel: "A shared" }),
    source({ id: "s4", siteRootKey: "site-b", culture: "en-US", displayLabel: "B EN" }),
  ];

  it("keeps only the selected website and culture (plus website-shared)", () => {
    expect(filterKnowledgeSourcesForStudioScope(rows, "site-a", "en-US").map((s) => s.id)).toEqual([
      "s1",
      "s3",
    ]);
    expect(filterKnowledgeSourcesForStudioScope(rows, "site-a", "ar-SA").map((s) => s.id)).toEqual([
      "s2",
      "s3",
    ]);
  });

  it("never leaks another website for a shared business profile", () => {
    expect(filterKnowledgeSourcesForStudioScope(rows, "site-b", "en-US").map((s) => s.id)).toEqual(["s4"]);
    expect(filterKnowledgeSourcesForStudioScope(rows, "site-b", "en-US").some((s) => s.siteRootKey === "site-a")).toBe(
      false,
    );
  });

  it("marks empty-culture sources as website-shared", () => {
    expect(isWebsiteSharedKnowledgeSource(rows[2]!)).toBe(true);
    expect(isWebsiteSharedKnowledgeSource(rows[0]!)).toBe(false);
  });
});
