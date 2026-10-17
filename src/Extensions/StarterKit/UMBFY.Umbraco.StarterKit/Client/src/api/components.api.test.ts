import { describe, expect, it } from "vitest";
import type { ComponentCatalogResponse } from "./components.api.js";

describe("component catalog contract", () => {
  it("describes the playground response shape used by the dashboard", () => {
    const sample: ComponentCatalogResponse = {
      groups: [{ id: "content", name: "Content", description: "", icon: "icon-article", sortOrder: 20, count: 1 }],
      items: [
        {
          id: "umbfy.component.hero",
          name: "Hero",
          description: "Intro",
          icon: "icon-picture",
          registryCategory: "heroes",
          playgroundGroup: "content",
          keywords: ["hero"],
          contentElementAlias: "umbfyHero",
          settingsElementAlias: "umbfyHeroSettings",
          viewFolder: "Hero",
          defaultVariantId: "centered",
          renderingStrategy: "RazorPartial",
          variants: [{ id: "centered", name: "Centered", description: "" }],
          capabilities: ["variants", "previewable"],
          requiredAssetDependencies: ["theme-css"],
          validationStatus: "validated",
          previewAvailable: true,
          registered: true,
        },
      ],
      total: 1,
      registeredCount: 1,
      variantCount: 1,
    };
    expect(sample.items[0].playgroundGroup).toBe("content");
    expect(sample.groups[0].id).toBe("content");
  });
});
