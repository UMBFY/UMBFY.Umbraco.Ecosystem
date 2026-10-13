import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";
import { ALL_PROPERTY_EDITOR_ALIASES } from "../constants.js";

describe("starter kit property editor manifests", () => {
  it("registers exactly 11 propertyEditorUi extensions", () => {
    const peUis = manifests.filter((m) => m.type === "propertyEditorUi");
    expect(peUis).toHaveLength(11);
  });

  it("covers all catalog aliases", () => {
    const aliases = manifests
      .filter((m) => m.type === "propertyEditorUi")
      .map((m) => m.alias);
    expect(aliases).toEqual([...ALL_PROPERTY_EDITOR_ALIASES]);
  });

  it("uses Plain.Json schema and sets elementName + lazy element", () => {
    for (const manifest of manifests) {
      if (manifest.type !== "propertyEditorUi") continue;
      const pe = manifest as UmbExtensionManifest & {
        elementName?: string;
        element?: unknown;
        meta?: { propertyEditorSchemaAlias?: string; label?: string; icon?: string; group?: string };
      };
      expect(pe.meta?.propertyEditorSchemaAlias).toBe("Umbraco.Plain.Json");
      expect(pe.elementName).toMatch(/^umbfy-sk-/);
      expect(pe.element).toBeTypeOf("function");
      expect(pe.meta?.label).toBeTruthy();
      expect(pe.meta?.icon).toMatch(/^icon-/);
      expect(pe.meta?.group).toBeTruthy();
    }
  });
});
