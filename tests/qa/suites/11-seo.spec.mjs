import { test, expect } from "@playwright/test";
import { open, SHOWCASE } from "../lib/site.mjs";

/** What a search engine sees: one title, one description, canonical, structured data, a clean sitemap. */
test.describe("SEO", () => {
  test("the home page carries its own title, description, canonical and structured data @critical", async ({ page }) => {
    await open(page, "/");
    await expect(page).toHaveTitle(/.+/);
    await expect(page.locator("head meta[name=description]")).toHaveCount(1);
    await expect(page.locator("head link[rel=canonical]")).toHaveCount(1);
    const ld = await page.locator("head script[type='application/ld+json'], script[type='application/ld+json']").first().textContent();
    expect(() => JSON.parse(ld), "the structured data is not valid JSON").not.toThrow();
  });

  test("showcase pages are noindex and stay out of the sitemap", async ({ page }) => {
    await open(page, SHOWCASE);
    await expect(page.locator("head meta[name=robots]")).toHaveAttribute("content", /noindex/i);

    const sitemap = await page.request.get(new URL("/sitemap.xml", process.env.UMBFY_QA_SITE ?? "https://qa-blank.test:44372").toString());
    expect(sitemap.status()).toBe(200);
    const xml = await sitemap.text();
    expect(xml, "a demonstration page is advertised in the sitemap").not.toContain("component-showcase");
    expect(xml).toContain("<urlset");
  });

  test("robots.txt answers and points at the sitemap", async ({ page }) => {
    const robots = await page.request.get(new URL("/robots.txt", process.env.UMBFY_QA_SITE ?? "https://qa-blank.test:44372").toString());
    expect(robots.status()).toBe(200);
    expect((await robots.text()).toLowerCase()).toContain("sitemap");
  });
});
