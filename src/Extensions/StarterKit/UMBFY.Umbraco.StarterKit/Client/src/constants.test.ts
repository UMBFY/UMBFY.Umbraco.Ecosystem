import { describe, expect, it } from "vitest";
import {
  STARTER_KIT_ALIAS_PREFIX,
  STARTER_KIT_ASSETS_PATH,
  STARTER_KIT_PACKAGE_ID,
} from "./constants.js";

describe("starter kit constants", () => {
  it("exposes stable package identity", () => {
    expect(STARTER_KIT_PACKAGE_ID).toBe("UMBFY.Umbraco.StarterKit");
    expect(STARTER_KIT_ALIAS_PREFIX).toBe("Umbfy.StarterKit");
    expect(STARTER_KIT_ASSETS_PATH).toBe("/App_Plugins/UMBFY.StarterKit/");
  });
});
