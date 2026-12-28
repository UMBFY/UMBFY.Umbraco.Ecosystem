import { describe, expect, it } from "vitest";
import en from "../lang/en.js";
import type {
  ComponentIntelligenceEntry,
  ComponentPropertyIntelligence,
} from "../api/content-studio-component-intelligence.api.js";
import { currentUse, PURPOSE_TERMS, takesNote, useTerm, withChange } from "./block-settings.helpers.js";

const field = (key: string, extra: Partial<ComponentPropertyIntelligence> = {}) =>
  ({ key, alias: key, name: key, uses: ["ai", "you", "never"], ...extra }) as ComponentPropertyIntelligence;

const block = (extra: Partial<ComponentIntelligenceEntry> = {}) =>
  ({
    key: "b",
    purpose: { purposeId: "hero", displayName: "Hero" },
    purposeSetBy: "automatic",
    aiMayUse: true,
    settingsRevision: 0,
    properties: [field("title"), field("body", { note: "Short" }), field("code", { use: "never" })],
    ...extra,
  }) as ComponentIntelligenceEntry;

describe("block settings", () => {
  it("sends what is set and leaves automatic things out", () => {
    expect(withChange(block(), { propertyKey: "title", use: "you" })).toEqual({
      purposeId: null,
      aiMayUse: true,
      fields: [
        { propertyKey: "title", use: "you", note: null },
        { propertyKey: "body", use: null, note: "Short" },
        { propertyKey: "code", use: "never", note: null },
      ],
      expectedRevision: 0,
    });
  });

  it("keeps a chosen purpose when something else changes, and can go back to automatic", () => {
    const chosen = block({ purposeSetBy: "ai", settingsRevision: 4 });
    expect(withChange(chosen, { aiMayUse: false })).toMatchObject({ purposeId: "hero", aiMayUse: false, expectedRevision: 4 });
    expect(withChange(chosen, { purposeId: null }).purposeId).toBeNull();
  });

  it("removes a note that was emptied", () => {
    expect(withChange(block(), { propertyKey: "body", note: "  " }).fields).toEqual([
      { propertyKey: "code", use: "never", note: null },
    ]);
  });

  it("takes notes only for fields that AI writes", () => {
    expect(takesNote(field("a"))).toBe(true);
    expect(takesNote(field("a", { use: "you" }))).toBe(false);
    expect(takesNote(field("a", { uses: [] }))).toBe(false);
    expect(currentUse(field("a", { uses: ["choice", "never"] }))).toBe("choice");
  });

  it("has a text for every purpose and use", () => {
    const terms = [...PURPOSE_TERMS.map(([, term]) => term), ...(["ai", "choice", "you", "never"] as const).map(useTerm)];
    const texts = en.contentStudio as Record<string, unknown>;
    expect(terms.filter((term) => !texts[term.replace("contentStudio_", "")])).toEqual([]);
  });
});
