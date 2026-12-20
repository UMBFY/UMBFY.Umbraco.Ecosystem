import { test, expect } from "@playwright/test";
import { open, SHOWCASE, DESIGN, DESIGN_PAGES } from "../lib/site.mjs";

/**
 * Pixel baselines for the pages that carry the design system. A changed screenshot fails the run; the
 * baseline is only rewritten when a person passes --update-snapshots, never by CI.
 */
const pages = [
  ["home", "/"],
  ["showcase-index", SHOWCASE],
  ...DESIGN_PAGES.map((slug) => [`design-${slug}`, DESIGN + slug + "/"]),
];

test.describe("Visual regression", () => {
  for (const [name, path] of pages) {
    test(`${name} looks as it did`, async ({ page }) => {
      const { status } = await open(page, path);
      expect(status, path).toBe(200);
      // Fonts and lazily loaded images settle before the shot, or the diff is noise rather than a change.
      await page.waitForLoadState("networkidle");
      await page.evaluate(() => document.fonts?.ready);
      // Playwright already puts the project name in the file, so the page name is enough here.
      await expect(page).toHaveScreenshot(`${name}.png`, { fullPage: true });
    });
  }
});
