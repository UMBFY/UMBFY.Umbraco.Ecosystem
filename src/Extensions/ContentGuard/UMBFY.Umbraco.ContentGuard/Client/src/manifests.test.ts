import { describe, expect, it } from "vitest";
import { manifests } from "./manifests.js";

describe("Content Guard manifests", () => {
  it("registers the dashboard", () => {
    expect(manifests.length).toBeGreaterThan(0);
    expect(manifests[0].alias).toBe("UMBFY.ContentGuard.Dashboard");
  });
});
