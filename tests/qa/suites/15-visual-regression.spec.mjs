import { existsSync, readFileSync } from "node:fs";
import { createRequire } from "node:module";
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

/**
 * The Blank starter site uses the visitor's own system font, and that is another font on every machine: lines
 * wrap elsewhere and the page gets another height. For the pictures, the system font is always Inter. Only the
 * theme's own font tokens are changed, so a component that stops using them still shows in the picture.
 */
const pinSystemFont = async (page) => {
  const file = createRequire(import.meta.url).resolve("@fontsource-variable/inter/files/inter-latin-wght-normal.woff2");
  const pinned = await page.evaluate(async (data) => {
    const bytes = Uint8Array.from(atob(data), (character) => character.charCodeAt(0));
    document.fonts.add(await new FontFace("QA System Font", bytes, { weight: "100 900" }).load());
    for (const element of document.querySelectorAll("[data-umbfy-theme], [data-umbfy-color-scheme]")) {
      const theme = getComputedStyle(element);
      for (const role of ["body", "display", "heading", "sans"]) {
        for (const token of [`--umbfy-font-family-${role}`, `--font-family-${role}`]) {
          const stack = theme.getPropertyValue(token).trim();
          if (stack.startsWith("system-ui")) element.style.setProperty(token, `"QA System Font", ${stack}`);
        }
      }
    }
    return getComputedStyle(document.body).fontFamily;
  }, readFileSync(file).toString("base64"));
  expect(pinned, "The font of the visual baselines").toContain("QA System Font");
};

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
      await pinSystemFont(page);
      await page.evaluate(() => document.fonts?.ready);
      // Playwright already puts the project name in the file, so the page name is enough here.
      await expect(page).toHaveScreenshot(`${name}.png`, { fullPage: true });
    });
  }
});
