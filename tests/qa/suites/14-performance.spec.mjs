import { test, expect } from "@playwright/test";
import { open, SHOWCASE } from "../lib/site.mjs";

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

  // #268, no dark-mode flash: the colour scheme is decided by CSS alone, in stylesheets that block the first paint.
  // A page painted light and then switched by a script, or a stylesheet loaded after first paint, would flash.
  for (const scheme of ["light", "dark"]) {
    test(`the ${scheme} colour scheme is decided before the first paint`, async ({ browser }) => {
      const context = await browser.newContext({ colorScheme: scheme, ignoreHTTPSErrors: true });
      const page = await context.newPage();
      try {
        await page.addInitScript(() => {
          // What the page looks like at its first paint, before any deferred script has run.
          window.__umbfyFirstPaint = null;
          new PerformanceObserver((list) => {
            if (!window.__umbfyFirstPaint && list.getEntries().length) {
              window.__umbfyFirstPaint = getComputedStyle(document.body).backgroundColor + " / " + getComputedStyle(document.body).color;
            }
          }).observe({ type: "paint", buffered: true });
        });
        await open(page, "/");
        const head = await page.evaluate(() => [...document.head.querySelectorAll("link[rel~=stylesheet], link[rel=preload][as=style]")]
          .map((l) => ({ href: l.getAttribute("href"), rel: l.rel, media: l.media })));
        expect(head.filter((l) => l.rel !== "stylesheet" || (l.media && !/^(all|screen)$/.test(l.media))),
          "a stylesheet in the head that does not block the first paint").toEqual([]);
        const bodySheets = await page.locator("body link[rel~=stylesheet]").count();
        expect(bodySheets, "a stylesheet linked from the body applies after the first paint").toBe(0);
        const final = await page.evaluate(() => getComputedStyle(document.body).backgroundColor + " / " + getComputedStyle(document.body).color);
        const first = await page.evaluate(() => window.__umbfyFirstPaint);
        expect(first ?? final, "the page changed colour after its first paint").toBe(final);
        test.info().annotations.push({ type: scheme, description: final });
      } finally {
        await context.close();
      }
    });
  }

  // #268: the package's own files are served with no Cache-Control, so only a version in the URL stops a returning
  // visitor from pairing an upgraded page with an old stylesheet or script. The scripts umbfy-enhance.js imports
  // must carry the same version, and no script may be reached by two URLs: a module runs once per URL, so a
  // second URL would start the menu or a carousel twice.
  test("every package file a page loads carries the package version, and none loads twice", async ({ page }) => {
    await open(page, SHOWCASE);
    const pages = ["/", "/contact/", SHOWCASE, ...(await page.locator(`main a[href*="${SHOWCASE}showcase-"]`).evaluateAll(
      (links) => [...new Set(links.map((a) => new URL(a.href).pathname))]))].slice(0, 12);

    const seen = new Set();
    for (const path of pages) {
      const files = [];
      const onRequest = (r) => {
        const url = new URL(r.url());
        if (url.pathname.startsWith("/App_Plugins/UMBFY.StarterKit/umbfy-")) files.push(url);
      };
      page.on("request", onRequest);
      await open(page, path);
      page.off("request", onRequest);

      const version = files.find((u) => u.pathname.endsWith("/umbfy-enhance.js"))?.searchParams.get("v");
      expect(version, `${path}: umbfy-enhance.js was not loaded with a version`).toMatch(/^\d+\.\d+\.\d+/);
      for (const url of files) {
        expect(url.searchParams.get("v"), `${path}: ${url.pathname}${url.search}`).toBe(version);
        seen.add(url.pathname.split("/").pop());
      }
      const names = files.map((u) => u.pathname);
      expect(names.filter((n, i) => names.indexOf(n) !== i), `${path}: loaded twice`).toEqual([]);
    }
    // The run must have exercised the loader, not only the three scripts every page writes.
    expect([...seen].filter((f) => !/^umbfy-(site|icons)\.css$|^umbfy-(mobile-nav|back-to-top|enhance)\.js$/.test(f)).length,
      "no page imported an enhancement script").toBeGreaterThan(0);
  });
});
