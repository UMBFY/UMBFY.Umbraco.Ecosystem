import { describe, expect, it } from "vitest";
import type { PageContentSection, PageQualityFinding } from "../../api/content-studio-page-content.api.js";
import { findingsFor, includedSections, plainText } from "./page-content.helpers.js";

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
