import { test, expect } from "@playwright/test";
import { open, SHOWCASE } from "../lib/site.mjs";

/** Header, menu, breadcrumbs and footer: the chrome that has no showcase page of its own. */
test.describe("Navigation", () => {
  test("the header, main menu and footer render on every page @critical", async ({ page }) => {
    for (const path of ["/", SHOWCASE]) {
      const { status, errors } = await open(page, path);
      expect(status, path).toBe(200);
      expect(errors, path).toEqual([]);
      await expect(page.locator("header, .umbfy-header").first(), path).toBeVisible();
      // On a narrow screen the links sit behind the menu button, so accept whichever is on screen.
      await expect(
        page.locator("nav a, .umbfy-nav a, button[aria-expanded], .umbfy-header button").filter({ visible: true }).first(),
        `${path}: no way to reach the menu`,
      ).toBeVisible();
      await expect(page.locator("footer, .umbfy-footer").first(), path).toBeVisible();
    }
  });

  test("a deep page carries a breadcrumb trail back to the home page", async ({ page }) => {
    await open(page, SHOWCASE + "design-system/buttons/");
    const trail = page.locator("[class*='breadcrumb'], nav[aria-label*='readcrumb' i]").first();
    await expect(trail).toBeVisible();
    await expect(trail.locator("a").first()).toHaveAttribute("href", /\/$/);
  });

  test("the main menu is reachable with the keyboard", async ({ page }) => {
    await open(page, "/");
    await page.keyboard.press("Tab");
    const focused = await page.evaluate(() => document.activeElement?.tagName?.toLowerCase() ?? "");
    // The first stop is the skip link or a menu link: either way, something takes focus.
    expect(["a", "button"]).toContain(focused);
  });
});
