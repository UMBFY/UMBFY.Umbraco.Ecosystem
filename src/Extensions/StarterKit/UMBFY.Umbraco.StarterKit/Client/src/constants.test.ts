import { describe, expect, it } from "vitest";
import {
  ALL_PROPERTY_EDITOR_ALIASES,
  PE_COLOR_TOKEN_PICKER,
  STARTER_KIT_ALIAS_PREFIX,
  STARTER_KIT_API_BASE_PATH,
  STARTER_KIT_ASSETS_PATH,
  STARTER_KIT_PACKAGE_ID,
} from "./constants.js";

describe("starter kit constants", () => {
  it("exposes stable package identity", () => {
    expect(STARTER_KIT_PACKAGE_ID).toBe("UMBFY.Umbraco.StarterKit");
    expect(STARTER_KIT_ALIAS_PREFIX).toBe("Umbfy.StarterKit");
    expect(STARTER_KIT_ASSETS_PATH).toBe("/App_Plugins/UMBFY.StarterKit/");
  });

  it("exposes API base path and PE aliases", () => {
    expect(STARTER_KIT_API_BASE_PATH).toBe(
      "/umbraco/management/api/v1/umbfy/starter-kit",
    );
    expect(PE_COLOR_TOKEN_PICKER).toBe(
      "Umbfy.StarterKit.PropertyEditorUi.ColorTokenPicker",
    );
    expect(ALL_PROPERTY_EDITOR_ALIASES).toHaveLength(10);
  });
});
