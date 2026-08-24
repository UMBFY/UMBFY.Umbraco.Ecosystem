import { describe, expect, it } from "vitest";
import { manifests as bundleManifests } from "./bundle.manifests.js";

describe("Media Order manifests", () => {
  it("bundle exports an empty manifests array (registration is via entrypoint)", () => {
    expect(bundleManifests).toHaveLength(0);
  });
});
