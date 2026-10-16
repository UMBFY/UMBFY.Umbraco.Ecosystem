import { describe, expect, it } from "vitest";
import {
  HERO_VARIANT_CHOICES,
  VisualDraftStore,
  normalizeHeroVariant,
  readRichTextMarkup,
  sampleHeroDraft,
  writeRichTextMarkup,
} from "./visual-draft.js";

describe("visual-draft", () => {
  it("normalizes legacy hero variants", () => {
    expect(normalizeHeroVariant("default")).toBe("centered");
    expect(normalizeHeroVariant("split")).toBe("split-left");
    expect(normalizeHeroVariant("mediaBackground")).toBe("background");
    expect(normalizeHeroVariant("split-right")).toBe("split-right");
    expect(HERO_VARIANT_CHOICES).toHaveLength(5);
  });

  it("preserves rich text object shape", () => {
    expect(readRichTextMarkup({ markup: "<p>Hi</p>" })).toBe("<p>Hi</p>");
    expect(writeRichTextMarkup({ markup: "<p>a</p>", blocks: [] }, "<p>b</p>")).toEqual({
      markup: "<p>b</p>",
      blocks: [],
    });
    expect(writeRichTextMarkup("<p>a</p>", "<p>b</p>")).toEqual({ markup: "<p>b</p>" });
  });

  it("tracks dirty state and rollback", () => {
    const store = new VisualDraftStore({
      content: { heading: { text: "A", element: "h1" } },
      settings: { variant: "centered" },
    });
    expect(store.dirty).toBe(false);
    store.setHeading({ schemaVersion: "x", text: "B", element: "h1" });
    expect(store.dirty).toBe(true);
    expect(store.getHeading().text).toBe("B");
    store.rollback();
    expect(store.dirty).toBe(false);
    expect(store.getHeading().text).toBe("A");
  });

  it("bumps revision on each mutation", () => {
    const store = new VisualDraftStore({ content: {}, settings: {} });
    const revs: number[] = [];
    store.subscribe((_d, r) => revs.push(r));
    store.setContentProperty("supportingText", "one");
    store.setVariant("minimal");
    expect(revs).toEqual([1, 2]);
    expect(store.getVariant()).toBe("minimal");
  });

  it("provides a sample Hero draft for Theme Designer canvas fallback", () => {
    const sample = sampleHeroDraft();
    expect(sample.settings.variant).toBe("centered");
    expect((sample.content.heading as { text: string }).text).toContain("Theme");
    expect(readRichTextMarkup(sample.content.description)).toContain("canvas");
  });
});
