import { test, expect } from "@playwright/test";
import { signIn, ensureSiteUnderTest, assertDisposable } from "../lib/backoffice.mjs";

/**
 * Puts the website into a known state once per run: the Component Showcase as the generator builds it now.
 * The installer is additive on purpose and never rewrites a page it made, so a run that only installed would
 * test whatever an earlier run left behind.
 */
test("the website carries a freshly generated Component Showcase", async ({ page }) => {
  // Removing and regenerating forty-odd pages is minutes of work on the SQLite development host.
  test.setTimeout(1_800_000);
  const { api } = await signIn(page);
  const site = await ensureSiteUnderTest(api);

  // This is the only step in the pipeline that deletes content. It never runs against a website the run does
  // not own unless the person running it named that website.
  assertDisposable(site);

  const removed = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "DELETE" });
  expect(removed.ok, JSON.stringify(removed.body)).toBe(true);

  // Removing forty-odd pages leaves Umbraco rebuilding its caches. On SQLite, installing into that leaves the
  // writer waiting on a locked database, so wait for the removal to settle before installing again.
  await expect.poll(
    async () => (await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`)).body?.installed,
    { timeout: 120_000, message: "the showcase was never reported as removed" },
  ).toBe(false);

  let installed = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "POST" });
  for (let attempt = 1; attempt <= 3; attempt++) {
    const locked = installed.body?.success === false && /database is locked/i.test(installed.body?.error ?? "");
    if (!locked) {
      break;
    }

    // The writer is still behind the removal. Back off and install again: the installer is additive and
    // identifies the pages it already made, so a second attempt finishes the set rather than duplicating it.
    test.info().annotations.push({ type: "retried", description: `install attempt ${attempt} found the database locked` });
    await page.waitForTimeout(30_000 * attempt);
    installed = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "POST" });
  }
  expect(installed.ok, JSON.stringify(installed.body)).toBe(true);
  expect(installed.body.success, JSON.stringify(installed.body)).not.toBe(false);
  expect(installed.body.warnings, "an install that warns is an install that dropped content").toEqual([]);

  const status = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`);
  expect(status.body.installed).toBe(true);
  expect(status.body.missingPages).toBe(0);
});
