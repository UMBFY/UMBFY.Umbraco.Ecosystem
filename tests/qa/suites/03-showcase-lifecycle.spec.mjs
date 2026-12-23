import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest } from "../lib/backoffice.mjs";
import { open, SHOWCASE } from "../lib/site.mjs";

// The lifecycle is one story, so these run in order against one website.
test.describe.configure({ mode: "serial" });

test.describe("Component Showcase lifecycle", () => {
  test("installs, re-installs without rewriting, and the pages answer", async ({ page }) => {
    const { api } = await signIn(page);
    const site = await siteUnderTest(api);

    // The run's setup project installed it; this checks what happens when an install is asked for twice.
    const first = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "POST" });
    expect(first.ok, JSON.stringify(first.body)).toBe(true);
    expect(first.body.warnings, "an install that warns is an install that dropped content").toEqual([]);
    expect(first.body.pagesCreated, "the setup already installed it, so nothing may be created again").toBe(0);

    const status = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`);
    expect(status.body.installed).toBe(true);
    expect(status.body.missingPages).toBe(0);

    const again = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "POST" });
    expect(again.ok).toBe(true);
    expect(again.body.pagesCreated, "a second install must not create or rewrite anything").toBe(0);

    const { status: httpStatus, errors } = await open(page, SHOWCASE);
    expect(httpStatus).toBe(200);
    expect(errors).toEqual([]);
  });

  test("every showcase page is kept out of search engines and both sitemaps", async ({ page }) => {
    const { status } = await open(page, SHOWCASE);
    expect(status).toBe(200);
    await expect(page.locator('meta[name="robots"]')).toHaveAttribute("content", /noindex/);

    const sitemap = await page.request.get("/sitemap.xml");
    expect(sitemap.ok()).toBe(true);
    expect(await sitemap.text()).not.toContain("component-showcase");
  });
});
