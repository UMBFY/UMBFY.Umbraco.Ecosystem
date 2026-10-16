import { describe, expect, it } from "vitest";
import { normalizeHeadingValue } from "./heading-editor.element.js";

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
