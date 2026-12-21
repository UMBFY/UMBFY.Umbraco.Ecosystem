import { existsSync } from "node:fs";
import { dirname, join } from "node:path";
import { fileURLToPath } from "node:url";
import { test, expect } from "@playwright/test";
import { open, SHOWCASE, DESIGN, DESIGN_PAGES } from "../lib/site.mjs";
import { record } from "../lib/acceptance.mjs";

/**
 * Pixel baselines for the pages that carry the design system. A changed screenshot fails the run; the
 * baseline is only rewritten when a person passes --update-snapshots, never by CI.
 *
 * A baseline belongs to one browser project on one operating system, because the same page rasterises
 * differently on each. Only Linux baselines are committed so far, so on a platform that has none this suite
 * reports every page as BLOCKED — with what to run to create them — instead of failing on their absence or
 * writing them from the very run that is meant to check them.
 */
const baselines = join(dirname(fileURLToPath(import.meta.url)), "..", "baselines", "15-visual-regression.spec.mjs-snapshots");
const baselineFor = (name, project) => join(baselines, `${name}-${project}-${process.platform}.png`);
const pages = [
  ["home", "/"],
  ["showcase-index", SHOWCASE],
  ...DESIGN_PAGES.map((slug) => [`design-${slug}`, DESIGN + slug + "/"]),
];

test.describe("Visual regression", () => {
  for (const [name, path] of pages) {
    test(`${name} looks as it did`, async ({ page }, testInfo) => {
      if (!existsSync(baselineFor(name, testInfo.project.name))) {
        record([{
          project: testInfo.project.name,
          component: "visual-regression",
          variant: name,
          result: "BLOCKED",
          reason: `no ${process.platform} baseline: run "npm run qa:starter-kit -- --update-snapshots --grep '${name} looks'" on this platform and commit it`,
        }]);
        testInfo.skip(true, `No ${process.platform} baseline for ${name}; reported as BLOCKED.`);
      }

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
