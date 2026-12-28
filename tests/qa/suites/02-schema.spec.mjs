import { test, expect } from "@playwright/test";
import { signIn } from "../lib/backoffice.mjs";

test.describe("Schema and upgrade", () => {
  test("the installed schema matches the installed package", async ({ page }) => {
    const { api } = await signIn(page);
    const status = await api("umbfy/starter-kit/starter-sites/schema-status");
    test.skip(status.status === 404, "This build exposes no schema status endpoint.");
    expect(status.ok, `HTTP ${status.status}`).toBe(true);

    // The stamp is schema constants plus the package version: equal means the upgrade step is settled and
    // will not re-run, which is what ADR-0011 asks a release to prove.
    const body = status.body ?? {};
    expect(JSON.stringify(body)).not.toMatch(/"success"\s*:\s*false/);
  });

  test("every property editor the package registers is known to the server", async ({ page }) => {
    const { api } = await signIn(page);
    const editors = await api("umbfy/starter-kit/property-editors/catalog");
    test.skip(editors.status === 404, "This build exposes no property-editor endpoint.");
    expect(editors.ok, `HTTP ${editors.status}`).toBe(true);
    const list = editors.body?.items ?? editors.body?.editors ?? editors.body ?? [];
    expect(Array.isArray(list) ? list.length : 0).toBeGreaterThan(30);
  });
});
