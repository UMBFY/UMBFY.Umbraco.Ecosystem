import { describe, expect, it } from "vitest";
import type { TranslationText, TranslationView } from "../../api/content-studio-translations.api.js";
import { acceptedTextIds, groupTexts, skippedByReason } from "./translation.helpers.js";

const text = (id: string, extra: Partial<TranslationText> = {}): TranslationText => ({
  id,
  groupId: "g",
  groupName: "Hero",
  name: id,
  kind: "shortText",
  source: "One",
  existing: "",
  translation: "En",
  shared: false,
  findings: [],
  ...extra,
});

describe("translation review", () => {
  it("accepts only translated, ticked and unchanged texts", () => {
    const view = {
      texts: [text("a"), text("failed", { translation: "" }), text("changed"), text("unticked")],
      changedTextIds: ["changed"],
    } as TranslationView;
    expect(acceptedTextIds(view, new Set(["unticked"]))).toEqual(["a"]);
  });

  it("groups texts by block in page order", () => {
    const groups = groupTexts([text("a"), text("b", { groupId: "h", groupName: "Quote" }), text("c")]);
    expect(groups.map((g) => [g.name, g.texts.map((t) => t.id)])).toEqual([
      ["Hero", ["a", "c"]],
      ["Quote", ["b"]],
    ]);
  });

  it("names every untranslated field once per reason", () => {
    expect(
      skippedByReason([
        { groupName: "Hero", name: "Photo", reason: "copied" },
        { groupName: "Hero", name: "Photo", reason: "copied" },
        { groupName: "", name: "Code", reason: "shared" },
      ]),
    ).toEqual([
      { reason: "copied", fields: ["Hero: Photo"] },
      { reason: "shared", fields: ["Code"] },
    ]);
  });
});
