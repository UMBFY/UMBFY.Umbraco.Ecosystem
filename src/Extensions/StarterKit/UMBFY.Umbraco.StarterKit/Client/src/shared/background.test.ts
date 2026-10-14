import { describe, expect, it } from "vitest";
import { backgroundSummary, previewBackground } from "./background.js";
import { BUILT_IN_BUTTON_STYLES, buttonPreviewStyle } from "./buttons.js";
import type { DesignScheme } from "../api/design.api.js";

const scheme = (id: string, name: string, background: string, foreground: string): DesignScheme => ({
  id, name, builtIn: true, background, foreground, muted: foreground, link: foreground, border: foreground, hover: background, checks: [],
});
const schemes = [scheme("brand", "Brand", "#2563EB", "#FFFFFF"), scheme("dark", "Dark", "#0F172A", "#F8FAFC"), scheme("page", "Page", "#FFFFFF", "#111111")];

describe("background picker helpers", () => {
  it("summarises every kind", () => {
    expect(backgroundSummary({ schemaVersion: "x", mode: "preset", kind: "scheme", schemeId: "brand" }, schemes)).toBe("Scheme: Brand");
    expect(backgroundSummary({ schemaVersion: "x", mode: "preset", kind: "gradient", gradient: { from: "brand", to: "dark" } }, schemes)).toBe("Gradient: Brand → Dark");
    expect(backgroundSummary({ schemaVersion: "x", mode: "preset", kind: "media", schemeId: "dark", overlayOpacity: 0.6 }, schemes)).toBe("Image + Dark overlay 60%");
    expect(backgroundSummary({ schemaVersion: "x", mode: "inherit", kind: "inherit" }, schemes)).toBe("Follows the theme");
  });

  it("previews with the theme's scheme colours", () => {
    expect(previewBackground({ schemaVersion: "x", mode: "preset", kind: "scheme", schemeId: "dark" }, schemes)).toContain("background:#0F172A;color:#F8FAFC");
    expect(previewBackground({ schemaVersion: "x", mode: "preset", kind: "gradient", gradient: { type: "linear", from: "brand", to: "dark", angle: 90 } }, schemes))
      .toContain("linear-gradient(90deg, #2563EB, #0F172A)");
  });
});

describe("button style helpers", () => {
  it("lists the six built-in styles", () => {
    expect(BUILT_IN_BUTTON_STYLES.map((s) => s.id)).toEqual(["primary", "secondary", "outline", "ghost", "text", "destructive"]);
  });

  it("previews solid styles in their scheme and the others in the page link colour", () => {
    expect(buttonPreviewStyle(BUILT_IN_BUTTON_STYLES[0], schemes, "large")).toContain("background:#2563EB;color:#FFFFFF");
    expect(buttonPreviewStyle(BUILT_IN_BUTTON_STYLES[2], schemes, "medium")).toContain("border:1px solid #111111");
  });
});
