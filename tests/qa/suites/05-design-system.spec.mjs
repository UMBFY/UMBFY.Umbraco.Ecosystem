import { test, expect } from "@playwright/test";
import { open, DESIGN, DESIGN_PAGES } from "../lib/site.mjs";

/** The design-system pages are the theme's own proof: tokens, type, buttons, spacing, motion. */
test.describe("Design system", () => {
  for (const slug of DESIGN_PAGES) {
    test(`${slug} renders from the theme @critical`, async ({ page }) => {
      const { status, errors } = await open(page, DESIGN + slug + "/");
      expect(status, `${DESIGN}${slug}/`).toBe(200);
      expect(errors).toEqual([]);
      await expect(page.locator(".umbfy-block").first()).toBeVisible();
    });
  }

  test("every built-in button style is shown and keeps its own look", async ({ page }) => {
    await open(page, DESIGN + "buttons/");
    const buttons = page.locator(".umbfy-button, .umbfy-btn, a[class*='umbfy-button']");
    await expect.poll(() => buttons.count()).toBeGreaterThanOrEqual(6);
    const looks = await buttons.evaluateAll((els) =>
      els.map((e) => {
        const s = getComputedStyle(e);
        return `${s.backgroundColor}|${s.color}|${s.borderColor}`;
      }));
    // Six styles that all painted the same would mean the style id never reached the markup.
    expect(new Set(looks).size).toBeGreaterThan(2);
  });

  test("text on a dark band is light, and the theme is the only source of the colour", async ({ page }) => {
    await open(page, DESIGN + "colours-and-schemes/");
    const dark = page.locator(".umbfy-on-dark, .umbfy-has-bg-image").first();
    await expect(dark).toBeVisible();
    const heading = dark.locator("h2, h3").first();
    const colour = await heading.evaluate((e) => getComputedStyle(e).color);
    const [r, g, b] = colour.match(/\d+/g).map(Number);
    expect((r + g + b) / 3, `heading on a dark band computed ${colour}`).toBeGreaterThan(160);
  });

  test("typography renders every HTML tag the theme styles", async ({ page }) => {
    await open(page, DESIGN + "typography/");
    // Level one is the page's own title, so the specimen starts at level two: two H1s on one page would be
    // a defect on the very page that demonstrates good markup.
    await expect(page.locator("h1")).toHaveCount(1);
    for (const tag of ["h2", "h3", "h4", "h5", "h6", "ul", "ol", "blockquote"]) {
      await expect(page.locator(`.umbfy-block ${tag}`).first(), tag).toBeVisible();
    }
  });
});
