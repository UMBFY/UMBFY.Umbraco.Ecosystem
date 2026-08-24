import { describe, expect, it } from "vitest";
import { manifests as mediaOrderManifests } from "./manifests.js";
import { manifests as entrypoints } from "./entrypoints/manifest.js";

describe("Media Order manifests", () => {
  it("registers a backoffice entry point using the Umbfy.MediaOrder alias prefix", () => {
    const entry = entrypoints.find((manifest) => manifest.type === "backofficeEntryPoint");
    expect(entry).toBeDefined();
    expect(entry?.alias).toBe("Umbfy.MediaOrder.Entrypoint");
  });

  it("registers the media collection sort action", () => {
    const sortAction = mediaOrderManifests.find((manifest) => manifest.alias === "Umbfy.MediaOrder.Sort");
    expect(sortAction?.type).toBe("collectionAction");
    expect(sortAction?.conditions?.[0]).toMatchObject({
      match: "Umb.Collection.Media",
    });
  });

  it("exposes a non-empty bundle", () => {
    expect([...entrypoints, ...mediaOrderManifests].length).toBeGreaterThan(0);
  });
});
