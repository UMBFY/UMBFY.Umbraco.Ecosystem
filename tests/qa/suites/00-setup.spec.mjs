import { test, expect } from "@playwright/test";
import { signIn, ensureSiteUnderTest } from "../lib/backoffice.mjs";

/**
 * Puts the website into a known state once per run: the Component Showcase as the generator builds it now.
 * The installer is additive on purpose and never rewrites a page it made, so a run that only installed would
 * test whatever an earlier run left behind.
 */
test("the website carries a freshly generated Component Showcase", async ({ page }) => {
  test.setTimeout(600_000);
  const { api } = await signIn(page);
  const site = await ensureSiteUnderTest(api);

  const removed = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "DELETE" });
  expect(removed.ok, JSON.stringify(removed.body)).toBe(true);

  // Removing forty-odd pages leaves Umbraco rebuilding its caches. On SQLite, installing into that leaves the
  // writer waiting on a locked database, so wait for the removal to settle and give one retry if it still is.
  await expect.poll(
    async () => (await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`)).body?.installed,
    { timeout: 120_000, message: "the showcase was never reported as removed" },
  ).toBe(false);

  let installed = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "POST" });
  if (installed.body?.success === false && /database is locked/i.test(installed.body?.error ?? "")) {
    test.info().annotations.push({ type: "retried", description: "the first install found the database locked" });
    await page.waitForTimeout(20_000);
    installed = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "POST" });
  }
  expect(installed.ok, JSON.stringify(installed.body)).toBe(true);
  expect(installed.body.success, JSON.stringify(installed.body)).not.toBe(false);
  expect(installed.body.warnings, "an install that warns is an install that dropped content").toEqual([]);

  const status = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`);
  expect(status.body.installed).toBe(true);
  expect(status.body.missingPages).toBe(0);
});
