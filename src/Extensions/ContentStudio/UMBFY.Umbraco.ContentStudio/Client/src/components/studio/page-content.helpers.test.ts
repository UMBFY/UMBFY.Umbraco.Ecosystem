import { describe, expect, it } from "vitest";
import type { PageContentSection, PageLinkSlot, PagePictureSlot, PageQualityFinding } from "../../api/content-studio-page-content.api.js";
import { chosenLinks, chosenPictures, findingsFor, gapsWithoutControl, generatedFor, includedSections, pictureId, plainText, slotName } from "./page-content.helpers.js";

const section = (sectionId: string, extra: Partial<PageContentSection> = {}): PageContentSection => ({
  sectionId,
  name: sectionId,
  purpose: "",
  state: "written",
  values: [],
  gaps: [],
  ...extra,
});

describe("page content review", () => {
  it("leaves out unticked and failed sections, and everything inside them", () => {
    const sections = [
      section("a"),
      section("row"),
      section("child", { parentSectionId: "row" }),
      section("grandchild", { parentSectionId: "child" }),
      section("broken", { state: "failed" }),
      section("in-broken", { parentSectionId: "broken" }),
    ];
    expect(includedSections(sections, new Set()).map((s) => s.sectionId)).toEqual(["a", "row", "child", "grandchild"]);
    expect(includedSections(sections, new Set(["row"])).map((s) => s.sectionId)).toEqual(["a"]);
  });

  it("sends only choices for places that still exist, and lists the other gaps", () => {
    const slot = (sectionId: string, name: string): PagePictureSlot => ({
      sectionId,
      slot: name,
      name,
      mandatory: false,
      idea: "",
      takesAltText: true,
      maxAltTextLength: 255,
      suggestions: [],
    });
    const slots = [slot("a", "photo"), slot("a", "cards[0].icon")];
    const choice = { mediaKey: "media", altText: "Alt" };
    const choices = new Map([
      [pictureId(slots[1]), choice],
      [pictureId({ sectionId: "a", slot: "cards[1].icon" }), choice],
    ]);
    expect(chosenPictures(slots, choices)).toEqual([{ sectionId: "a", slot: "cards[0].icon", ...choice }]);

    const gap = (propertyAlias: string, kind: "image" | "link" = "image") => ({
      kind,
      propertyAlias,
      propertyName: propertyAlias,
      mandatory: false,
    });
    const gaps = [gap("photo"), gap("cards.icon"), gap("legacy"), gap("photo", "link")];
    expect(gapsWithoutControl(section("a", { gaps }), slots)).toEqual([gaps[2], gaps[3]]);
    expect(gapsWithoutControl(section("b", { gaps }), slots)).toEqual(gaps);
  });

  it("sends the links of places that still exist, and does not list them as work for later", () => {
    const link = (slot: string): PageLinkSlot => ({
      sectionId: "a", slot, name: slot, mandatory: true, kind: "link", text: "", suggestions: [],
    });
    const choices = new Map([
      ["a/cta", { documentKey: "k", url: "", text: "Book" }],
      ["a/rows[0].more", { documentKey: "", url: "https://example.com", text: "" }],
      ["a/gone", { documentKey: "k", url: "", text: "" }],
    ]);
    const slots = [link("cta"), link("rows[0].more"), link("empty")];
    expect(chosenLinks(slots, choices)).toEqual([
      { sectionId: "a", slot: "cta", documentKey: "k", url: null, text: "Book" },
      { sectionId: "a", slot: "rows[0].more", documentKey: null, url: "https://example.com", text: "" },
    ]);

    const gap = (propertyAlias: string, kind: "link" | "content-reference" | "value") => ({
      kind, propertyAlias, propertyName: propertyAlias, mandatory: true,
    });
    const gaps = [gap("cta", "content-reference"), gap("rows.more", "link"), gap("code", "value")];
    expect(gapsWithoutControl(section("a", { gaps }), [], slots)).toEqual([gaps[2]]);
  });

  it("numbers the fields of list items", () => {
    expect(slotName({ slot: "photo", name: "Photo" })).toBe("Photo");
    expect(slotName({ slot: "cards[1].icon", name: "Icon" })).toBe("Icon (2)");
  });

  it("shows a generated picture only at its own place", () => {
    const picture = { id: "p", sectionId: "a", slot: "cards[1].icon", description: "", canApprove: true };
    expect(generatedFor({ sectionId: "a", slot: "cards[1].icon" }, [picture])).toEqual([picture]);
    expect(generatedFor({ sectionId: "a", slot: "cards[0].icon" }, [picture])).toEqual([]);
    expect(generatedFor({ sectionId: "b", slot: "cards[1].icon" }, [picture])).toEqual([]);
  });

  it("shows rich text as readable plain text", () => {
    expect(plainText("richText", "<h2>Title</h2><p>One<br>two</p><ul><li>First</li></ul>")).toBe("Title\nOne\ntwo\n• First");
    expect(plainText("shortText", "a < b")).toBe("a < b");
  });
});

describe("findingsFor", () => {
  const finding = (rule: PageQualityFinding["rule"], severity: "warning" | "info", sectionId: string | null) =>
    ({ rule, severity, sectionId, detail: "" }) satisfies PageQualityFinding;
  const all = [
    finding("no-link", "info", null),
    finding("intro-missing", "warning", null),
    finding("heading-order", "warning", "s1"),
  ];

  it("separates page findings from section findings, warnings first", () => {
    expect(findingsFor(all).map((f) => f.rule)).toEqual(["intro-missing", "no-link"]);
    expect(findingsFor(all, "s1").map((f) => f.rule)).toEqual(["heading-order"]);
    expect(findingsFor(all, "s2")).toEqual([]);
  });
});
