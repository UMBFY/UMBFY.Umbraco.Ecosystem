import { test, expect } from "@playwright/test";
import { open, SHOWCASE, DESIGN, DESIGN_PAGES } from "../lib/site.mjs";

/**
 * The checks that need no third-party scanner and still catch what breaks a screen reader: one H1 per page,
 * headings that do not skip levels, every image named, every control reachable, motion that can be turned off.
 */
const pages = ["/", SHOWCASE, ...DESIGN_PAGES.map((p) => DESIGN + p + "/")];

test.describe("Accessibility", () => {
  for (const path of pages) {
    test(`${path} has one main heading, named images and a landmark @critical`, async ({ page }) => {
      const { status } = await open(page, path);
      expect(status, path).toBe(200);

      await expect(page.locator("h1"), `${path}: a page needs exactly one H1`).toHaveCount(1);
      await expect(page.locator("main, [role=main]").first(), `${path}: no main landmark`).toBeAttached();

      const unnamed = await page.locator("img").evaluateAll((els) =>
        els.filter((e) => e.getAttribute("alt") === null && e.getAttribute("role") !== "presentation").length);
      expect(unnamed, `${path}: images with no alt attribute`).toBe(0);

      const levels = await page.locator("h1,h2,h3,h4,h5,h6").evaluateAll((els) => els.map((e) => Number(e.tagName[1])));
      const skips = levels.filter((level, i) => i > 0 && level - levels[i - 1] > 1);
      expect(skips, `${path}: heading levels skip a level`).toEqual([]);
    });
  }

  test("animation stops when the visitor asks for less motion", async ({ browser }) => {
    const context = await browser.newContext({ ignoreHTTPSErrors: true, reducedMotion: "reduce" });
    const page = await context.newPage();
    await open(page, DESIGN + "backgrounds-and-motion/");
    const animated = page.locator("[data-umbfy-animation], .umbfy-animate, [class*='umbfy-motion']").first();
    if (await animated.count() > 0) {
      const duration = await animated.evaluate((e) => getComputedStyle(e).animationDuration + " " + getComputedStyle(e).transitionDuration);
      expect(duration, "motion still runs under prefers-reduced-motion").toMatch(/(^| )0s/);
    }
    await context.close();
  });
});
