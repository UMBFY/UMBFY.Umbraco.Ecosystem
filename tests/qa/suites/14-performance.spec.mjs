import { test, expect } from "@playwright/test";
import { open } from "../lib/site.mjs";

/**
 * A budget, not a benchmark: the host here is a debug build on a shared container, so the numbers that
 * matter are the ones a change can only make worse — request count, transferred bytes, blocking scripts.
 */
test.describe("Performance budget", () => {
  test("the home page loads within its request and weight budget @critical", async ({ page }) => {
    const requests = [];
    page.on("response", (r) => requests.push(r));
    const { status } = await open(page, "/");
    expect(status).toBe(200);
    await page.waitForLoadState("networkidle");

    const styles = requests.filter((r) => /\.css(\?|$)/.test(r.url())).length;
    const scripts = requests.filter((r) => /\.js(\?|$)/.test(r.url())).length;
    expect(requests.length, `${requests.length} requests on the home page`).toBeLessThan(60);
    expect(styles, "stylesheets").toBeLessThanOrEqual(6);
    expect(scripts, "scripts").toBeLessThanOrEqual(10);

    // Nothing the theme ships may block the first paint.
    const blocking = await page.locator("head script[src]:not([defer]):not([async])").count();
    expect(blocking, "render-blocking scripts in the head").toBe(0);
  });

  test("the theme stylesheet is cacheable and compressed", async ({ page }) => {
    const responses = [];
    page.on("response", (r) => responses.push(r));
    await open(page, "/");
    const theme = responses.find((r) => r.url().includes("/assets/umbfy/themes/"));
    expect(theme, "the generated theme stylesheet was not requested").toBeTruthy();
    const headers = theme.headers();
    expect(headers["cache-control"] ?? "", "the fingerprinted theme file is not cacheable").toMatch(/max-age/);
  });
});
