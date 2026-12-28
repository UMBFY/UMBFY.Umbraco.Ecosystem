import { describe, expect, it } from "vitest";
import { buttonHoverPreviewStyle, buttonLookStyle, buttonPreviewStyle, BUILT_IN_BUTTON_STYLES } from "./buttons.js";

const schemes = [
  { id: "brand", background: "#2563EB", foreground: "#FFFFFF", link: "#2563EB" },
  { id: "page", background: "#FFFFFF", foreground: "#0F172A", link: "#2563EB" },
];

describe("button look previews", () => {
  it("renders Normal and Hover twins for solid buttons", () => {
    const primary = BUILT_IN_BUTTON_STYLES[0];
    const normal = buttonPreviewStyle(primary, schemes, "medium");
    const hover = buttonHoverPreviewStyle(primary, schemes, "medium");
    expect(normal).toContain("background:#2563EB");
    expect(hover).not.toBe(normal);
    expect(hover).toMatch(/background:#/i);
  });

  it("keeps outline buttons transparent until hover", () => {
    const outline = BUILT_IN_BUTTON_STYLES.find((s) => s.id === "outline")!;
    expect(buttonLookStyle(outline, schemes, "small", "normal")).toContain("background:transparent");
    expect(buttonLookStyle(outline, schemes, "small", "hover")).toContain("color-mix");
  });
});
