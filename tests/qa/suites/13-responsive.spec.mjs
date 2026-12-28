import { test, expect } from "@playwright/test";
import { open, SHOWCASE, DESIGN } from "../lib/site.mjs";

/** The same pages at each width: nothing may spill sideways, and the menu must still be reachable. */
const pages = ["/", SHOWCASE, DESIGN + "sections-and-spacing/", DESIGN + "buttons/"];

test.describe("Responsive", () => {
  for (const path of pages) {
    test(`${path} fits the viewport @critical`, async ({ page }, testInfo) => {
      const { status } = await open(page, path);
      expect(status, path).toBe(200);

      const width = page.viewportSize().width;
      const overflow = await page.evaluate(() => {
        const doc = document.documentElement;
        return { scroll: doc.scrollWidth, client: doc.clientWidth };
      });
      // A few pixels of rounding are normal; a block wider than the screen is a layout defect.
      expect(overflow.scroll - overflow.client, `${path} at ${testInfo.project.name} (${width}px) scrolls sideways`)
        .toBeLessThanOrEqual(2);

      // At this width the other one is hidden by the theme, so ask for whichever is on screen.
      const menu = page.locator("nav a, .umbfy-nav a, button[aria-expanded], .umbfy-header button")
        .filter({ visible: true }).first();
      await expect(menu, `${path}: no way to reach the menu at ${width}px`).toBeVisible();
    });
  }
});
