import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";

describe("dashboard manifests", () => {
  it("joins the UMBFY section with pages that exist", () => {
    const navigation = manifests.find((m) => (m.type as string) === "umbfyPackageNavigation") as unknown as {
      meta: { section: string; items: Array<{ path: string; dashboard?: string }> };
    };
    expect(navigation.meta.items.length).toBeGreaterThan(0);
    for (const item of navigation.meta.items) {
      const page = manifests.find((m) => m.alias === item.dashboard);
      expect(page?.type).toBe("dashboard");
      // The section the dashboard is in is the permission.
      expect((page as { conditions?: Array<{ match?: string }> }).conditions?.[0].match).toBe(navigation.meta.section);
    }
  });
});
