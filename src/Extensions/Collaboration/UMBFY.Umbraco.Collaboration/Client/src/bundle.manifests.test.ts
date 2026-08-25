import { describe, expect, it } from "vitest";
import { manifests as bundleManifests } from "./bundle.manifests.js";
import { HEADER_APP_ALIAS, manifests } from "./manifests.js";

describe("Collaboration manifests", () => {
  it("exports a header app proof extension", () => {
    expect(bundleManifests).toHaveLength(1);
    expect(manifests[0]?.type).toBe("headerApp");
    expect(manifests[0]?.alias).toBe(HEADER_APP_ALIAS);
    expect(manifests[0]?.alias.startsWith("UMBFY.Collaboration.")).toBe(true);
  });
});
