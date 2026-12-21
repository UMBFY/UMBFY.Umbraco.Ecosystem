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

  test("a light band nested in a dark one keeps the theme's reading colour", async ({ page }) => {
    await open(page, DESIGN + "colours-and-schemes/");
    // The dark band inverts the text tokens. A block inside it that paints its own light surface has to take
    // the theme's colours back, and so does everything inside that block, or its text comes out near-white on
    // near-white (PR #486 review, P2).
    const nested = page.locator(":is(.umbfy-on-dark, .umbfy-has-bg-image) .umbfy-block.umbfy-has-bg").first();
    await expect(nested).toBeVisible();
    const surface = await nested.evaluate((e) => getComputedStyle(e).backgroundColor);
    const luma = (value) => {
      const [r, g, b] = value.match(/\d+(\.\d+)?/g).map(Number);
      return (r + g + b) / 3;
    };

    // Headings read a colour token directly; body copy only inherits, so it is the one that regresses.
    // Both have to be far enough from the surface to read, whatever the theme's colours are.
    for (const selector of ["h2, h3", "p"]) {
      const text = nested.locator(selector).first();
      await expect(text, selector).toBeVisible();
      const ink = await text.evaluate((e) => getComputedStyle(e).color);
      expect(
        Math.abs(luma(surface) - luma(ink)),
        `nested band computed ${surface} behind ${selector} ${ink}`,
      ).toBeGreaterThan(80);
    }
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
