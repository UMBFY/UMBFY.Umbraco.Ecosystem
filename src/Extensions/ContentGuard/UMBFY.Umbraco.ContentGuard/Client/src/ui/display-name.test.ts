import { describe, expect, it } from "vitest";
import { isGuidLike, resolveEditorDisplayName } from "./display-name.js";

describe("resolveEditorDisplayName", () => {
  it("prefers resolved content names", () => {
    expect(
      resolveEditorDisplayName(
        ["About", "7f3a9394-0c3f-4623-8ea6-fab171966bc5"],
        "this item",
      ),
    ).toBe("About");
  });

  it("skips raw GUID candidates", () => {
    expect(
      resolveEditorDisplayName(["7f3a9394-0c3f-4623-8ea6-fab171966bc5"], "this item"),
    ).toBe("this item");
  });

  it("falls back when metadata is missing", () => {
    expect(resolveEditorDisplayName([null, undefined, ""], "this item")).toBe("this item");
  });

  it("detects guid-like values", () => {
    expect(isGuidLike("7f3a9394-0c3f-4623-8ea6-fab171966bc5")).toBe(true);
    expect(isGuidLike("Orderslip")).toBe(false);
  });
});
