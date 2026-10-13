import { describe, expect, it } from "vitest";
import { TEXT_PRESETS, elementsFromConfig, typographySummary } from "./typography.js";
import { contrastRatio, documentKeyFrom } from "../api/design.api.js";

describe("typography picker helpers", () => {
  it("maps every editor preset onto a distinct theme role", () => {
    expect(new Set(TEXT_PRESETS.map((p) => p.roleId)).size).toBe(TEXT_PRESETS.length);
    expect(TEXT_PRESETS.map((p) => p.name)).toEqual([
      "Display XL", "Display L", "Display M", "Heading XL", "Heading L", "Heading M", "Heading S",
      "Body L", "Body M", "Body S", "Caption", "Eyebrow",
    ]);
  });

  it("reads allowed elements from configuration and drops unsafe ones", () => {
    expect(elementsFromConfig("h2, h3,script,P,h2")).toEqual(["h2", "h3", "p"]);
    expect(elementsFromConfig([{ value: "h1" }, "div"])).toEqual(["h1", "div"]);
    expect(elementsFromConfig(undefined)).toEqual([]);
  });

  it("summarises element and look separately", () => {
    expect(
      typographySummary({ schemaVersion: "x", mode: "preset", element: "h2", roleId: "type.display-l", weight: "bold" }, TEXT_PRESETS, "h3"),
    ).toBe("H2 · Display L · Bold");
    expect(typographySummary({ schemaVersion: "x", mode: "preset", responsive: { mobile: "type.h3" } }, TEXT_PRESETS, "h3")).toBe(
      "H3 · Theme size · per device",
    );
  });
});

describe("design palette helpers", () => {
  it("finds the document behind a block workspace", () => {
    const key = "0b0cb703-2748-4faf-8f12-6d24878c58f5";
    expect(documentKeyFrom({ entityType: "document", unique: key.toUpperCase() }, "/")).toBe(key);
    expect(documentKeyFrom({ entityType: "block", unique: "x" }, `/umbraco/section/content/workspace/document/edit/${key}/invariant/tab/content`)).toBe(key);
    expect(documentKeyFrom(undefined, "/umbraco/section/settings")).toBeUndefined();
  });

  it("computes WCAG contrast like the server", () => {
    expect(contrastRatio("#000000", "#ffffff")).toBe(21);
    expect(contrastRatio("#777777", "#ffffff")).toBeCloseTo(4.48, 1);
  });
});

describe("theme designer ids", () => {
  it("derives safe, unique ids that never shadow built-in schemes or buttons", async () => {
    const { idFromName } = await import("./theme-designer.js");
    expect(idFromName("Forest Green", [])).toBe("forest-green");
    expect(idFromName("Forest Green", ["forest-green"])).toBe("forest-green-2");
    expect(idFromName("Brand", [])).toBe("brand-2");
    expect(idFromName("Primary", [])).toBe("primary-2");
    expect(idFromName("9 lives!", [])).toBe("c-9-lives");
    expect(idFromName("<script>", [])).toBe("script");
  });
});
