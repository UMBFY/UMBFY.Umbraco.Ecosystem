import { describe, expect, it } from "vitest";
import { headingOptionsSummary, normalizeHeadingValue } from "./heading-editor.element.js";

describe("normalizeHeadingValue", () => {
  it("keeps legacy plain text", () => {
    expect(normalizeHeadingValue("Hello")).toMatchObject({ text: "Hello", element: "h2", line: "none" });
  });

  it("normalizes tag, weight, line, lineWidth and eyebrow none", () => {
    const v = normalizeHeadingValue({
      text: "We build",
      element: "h1",
      eyebrow: "Studio",
      eyebrowPosition: "none",
      eyebrowAlign: "end",
      weight: "d",
      line: "eyebrow-top",
      lineWidth: "s",
    });
    expect(v.element).toBe("h1");
    expect(v.eyebrowPosition).toBe("none");
    expect(v.weight).toBe("d");
    expect(v.line).toBe("eyebrow-top");
    expect(v.lineWidth).toBe("s");
    expect(v.eyebrowAlign).toBe("end");
  });

  it("falls back invalid values", () => {
    const v = normalizeHeadingValue({
      element: "div",
      eyebrowPosition: "side",
      weight: "xxl",
      line: "full",
      lineWidth: "xl",
      eyebrowAlign: "justify",
    });
    expect(v.element).toBe("h2");
    expect(v.eyebrowPosition).toBe("top");
    expect(v.weight).toBe("m");
    expect(v.line).toBe("none");
    expect(v.lineWidth).toBe("m");
    expect(v.eyebrowAlign).toBe("start");
  });

  it("accepts all HTML tags as single-select values", () => {
    for (const el of ["h1", "h2", "h3", "h4", "h5", "h6", "p"]) {
      expect(normalizeHeadingValue({ element: el }).element).toBe(el);
    }
  });

  it("accepts top/bottom/none eyebrow and short/medium/long line width", () => {
    expect(normalizeHeadingValue({ eyebrowPosition: "top" }).eyebrowPosition).toBe("top");
    expect(normalizeHeadingValue({ eyebrowPosition: "bottom" }).eyebrowPosition).toBe("bottom");
    expect(normalizeHeadingValue({ eyebrowPosition: "none" }).eyebrowPosition).toBe("none");
    expect(normalizeHeadingValue({ lineWidth: "s" }).lineWidth).toBe("s");
    expect(normalizeHeadingValue({ lineWidth: "m" }).lineWidth).toBe("m");
    expect(normalizeHeadingValue({ lineWidth: "l" }).lineWidth).toBe("l");
  });

  it("accepts all decorative line placements", () => {
    for (const line of ["none", "top", "bottom", "eyebrow-top", "eyebrow-bottom"] as const) {
      expect(normalizeHeadingValue({ line }).line).toBe(line);
    }
  });

  it("returns defaults for empty input", () => {
    expect(normalizeHeadingValue(undefined)).toMatchObject({
      text: "",
      element: "h2",
      eyebrowPosition: "top",
      weight: "m",
      line: "none",
      lineWidth: "m",
    });
    expect(normalizeHeadingValue(null)).toMatchObject({ text: "", element: "h2" });
  });
});

describe("heading alignment (0.87)", () => {
  it("reads values saved before 0.87: start follows the section, centre / end stay fixed", () => {
    expect(normalizeHeadingValue({ text: "A", eyebrowAlign: "start" }).align).toBe("auto");
    expect(normalizeHeadingValue({ text: "A" }).align).toBe("auto");
    expect(normalizeHeadingValue({ text: "A", eyebrowAlign: "center" }).align).toBe("center");
    expect(normalizeHeadingValue({ text: "A", eyebrowAlign: "end" }).align).toBe("end");
    expect(normalizeHeadingValue("Plain").align).toBe("auto");
  });

  it("keeps an explicit choice, including Left", () => {
    for (const align of ["auto", "start", "center", "end"] as const) {
      expect(normalizeHeadingValue({ align, eyebrowAlign: "start" }).align).toBe(align);
    }
    expect(normalizeHeadingValue({ align: "justify" }).align).toBe("auto");
  });

  it("summarises everything the closed options panel holds", () => {
    expect(headingOptionsSummary(normalizeHeadingValue({}))).toBe("H2 · Medium · Follow section");
    expect(headingOptionsSummary(normalizeHeadingValue({ element: "h1", weight: "d", align: "center" }))).toBe(
      "H1 · Display · Centre",
    );
    expect(headingOptionsSummary(normalizeHeadingValue({ eyebrow: "Hi", eyebrowPosition: "bottom", line: "top" }))).toBe(
      "H2 · Medium · Follow section · Eyebrow “Hi” below · Line above heading",
    );
    expect(headingOptionsSummary(normalizeHeadingValue({ eyebrow: "Hi", eyebrowPosition: "none" }))).toBe(
      "H2 · Medium · Follow section · Eyebrow “Hi” hidden",
    );
  });

  it("names the tag actually in use, not only the saved one", () => {
    expect(headingOptionsSummary(normalizeHeadingValue({ element: "h2" }), "h3")).toContain("H3");
  });

  it("says nothing about an eyebrow that holds only spaces", () => {
    expect(headingOptionsSummary(normalizeHeadingValue({ eyebrow: "   " }))).toBe("H2 · Medium · Follow section");
  });

  it("shortens a long eyebrow instead of filling the line", () => {
    const summary = headingOptionsSummary(normalizeHeadingValue({ eyebrow: "A rather long eyebrow line for one block" }));
    expect(summary).toContain("…");
    expect(summary.length).toBeLessThan(80);
  });

});
