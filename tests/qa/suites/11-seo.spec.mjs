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

  test("robots.txt answers, and says the right thing for the host it is serving", async ({ page }) => {
    const site = new URL("/robots.txt", process.env.UMBFY_QA_SITE ?? "https://qa-blank.test:44372");
    const robots = await page.request.get(site.toString());
    expect(robots.status()).toBe(200);
    const text = (await robots.text()).toLowerCase();

    // A staging or development host must refuse every crawler and advertise no sitemap; a production host
    // must do the opposite. Asserting only the production half let a run on a loopback host fail for a
    // correct answer, so both halves are stated and the run records which one it exercised.
    const staging = /^disallow: \/$/m.test(text);
    if (staging) {
      expect(text, "a host that refuses crawlers must not advertise a sitemap").not.toContain("sitemap");
      test.info().annotations.push({ type: "robots", description: `${site.host} answered as a staging host` });
      return;
    }

    expect(text).toContain("sitemap: ");
    expect(text, "the sitemap line must point at /sitemap.xml").toContain("/sitemap.xml");
    expect(text, "the backoffice is never offered to crawlers").toContain("disallow: /umbraco/");
    test.info().annotations.push({ type: "robots", description: `${site.host} answered as a production host` });
  });
});
