import { describe, expect, it } from "vitest";
import { resolveMediaPickerStartLocation } from "./media-picker-start-location";

describe("media picker initial location", () => {
  it("opens the first assigned folder when Media root access is denied", () => {
    expect(resolveMediaPickerStartLocation(undefined, undefined, false, ["test-folder", "other-folder"])).toEqual({
      startUnique: "test-folder",
      rememberedUnique: undefined,
    });
  });

  it("does not reopen another user's remembered folder for a restricted user", () => {
    expect(resolveMediaPickerStartLocation(undefined, "previous-user-folder", false, ["test-folder"])).toEqual({
      startUnique: "test-folder",
      rememberedUnique: undefined,
    });
  });

  it("preserves an explicit start node and unrestricted picker memory", () => {
    expect(resolveMediaPickerStartLocation("configured-folder", "remembered-folder", true, [])).toEqual({
      startUnique: "configured-folder",
      rememberedUnique: "remembered-folder",
    });
  });
});
