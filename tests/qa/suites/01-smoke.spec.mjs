import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest, backofficeOrigin } from "../lib/backoffice.mjs";
import { open } from "../lib/site.mjs";

test.describe("Smoke @critical", () => {
  test("the website answers and renders Starter Kit markup", async ({ page }) => {
    const { status, errors } = await open(page, "/");
    expect(status).toBe(200);
    expect(await page.locator(".umbfy-site, body.umbfy-site").count()).toBeGreaterThan(0);
    expect(errors).toEqual([]);
  });

  test("the backoffice signs an administrator in and issues an API token", async ({ page }) => {
    const { api } = await signIn(page);
    const site = await siteUnderTest(api);
    expect(site.homeKey).toMatch(/^[0-9a-f-]{36}$/i);
    expect(page.url()).toContain(backofficeOrigin());
  });
});
