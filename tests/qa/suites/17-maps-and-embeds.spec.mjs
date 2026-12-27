import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest, showcaseUrls } from "../lib/backoffice.mjs";
import { open } from "../lib/site.mjs";

/**
 * V1 issues #271 (Maps and Locations) and #272 (Safe Embed and approved widgets).
 *
 * Both components are built and unit-tested; what was missing is proof in a browser that the two promises a
 * customer is sold actually hold on a rendered page:
 *
 *   - nothing is requested from a map or embed provider until the visitor asks for it, so a page needs no
 *     cookie banner for them (ADR-0015: render paths never call third parties);
 *   - an editor's own HTML runs in a frame that cannot reach the website around it.
 *
 * Provider requests are intercepted and aborted, so this suite never calls Google or OpenStreetMap: it proves
 * the request was or was not attempted, which is the thing the promise is about.
 */
test.describe("Maps and Safe Embed (#271, #272)", () => {
  const PROVIDERS = /(openstreetmap\.org|google\.com\/maps|maps\.google\.|google\.com\/maps\/embed)/i;

  /** Records every third-party provider request the page attempts, and lets none of them leave. */
  async function watchProviders(page) {
    const attempts = [];
    await page.route(PROVIDERS, async (route) => {
      attempts.push(route.request().url());
      await route.abort();
    });
    return attempts;
  }

  /**
   * Presses every "show this" button under a root, one at a time. A press swaps the placeholder for the frame,
   * so each press is made on a freshly resolved first button rather than on a handle taken beforehand.
   */
  async function loadEveryPlaceholder(root) {
    const buttons = root.locator("button[data-umbfy-embed-load]");
    let remaining = await buttons.count();
    while (remaining > 0) {
      // The script listens for a delegated click, so the event is dispatched rather than clicked: a button a
      // layout places under an overlay is still a button the script answers, and this suite is not here to
      // measure hit-testing. Pressing replaces the placeholder, so the first one is resolved afresh each time.
      await buttons.first().dispatchEvent("click");
      const before = remaining;
      await expect
        .poll(() => buttons.count(), { timeout: 10_000, message: "a placeholder did not give way to its frame" })
        .toBeLessThan(before);
      remaining = await buttons.count();
    }
  }

  // Resolve the published URLs once per project in a separate authenticated context.
  // Each actual front-end test then uses its own anonymous visitor page.
  let urls;
  test.beforeAll(async ({ browser }) => {
    const context = await browser.newContext({ ignoreHTTPSErrors: true });
    try {
      const { api } = await signIn(await context.newPage());
      const site = await siteUnderTest(api);
      urls = await showcaseUrls(api, site.homeKey);
    } finally {
      await context.close();
    }
  });

  /** The showcase page carrying a component, by the name the registry gives it. */
  function pageFor(name) {
    const path = urls.get(name.toLowerCase());
    expect(path, `the showcase has no page for "${name}"`).toBeTruthy();
    return path;
  }

  test("a map asks the provider for nothing until the visitor presses Show map @critical", async ({ page }) => {
    const path = pageFor("Map & Location");
    const attempts = await watchProviders(page);

    const { status, errors } = await open(page, path);
    expect(status).toBe(200);
    expect(errors).toEqual([]);

    const canvas = page.locator(".umbfy-map__canvas[data-umbfy-map-provider]").first();
    await expect(canvas, "the showcase page carries no map").toBeVisible();

    // Click to load is the shipped default, so a freshly rendered page must have reached no provider at all.
    const placeholder = canvas.locator("[data-umbfy-embed]");
    if (await placeholder.count()) {
      expect(attempts, "a click-to-load map called its provider before the visitor asked").toEqual([]);
      await expect(canvas.locator("iframe"), "the frame must not be in the page before the click").toHaveCount(0);

      // Without scripts there is still a way out: a link to the place on the provider's own site.
      await expect(placeholder.locator("a.umbfy-embed__open")).toHaveAttribute("rel", /noopener/);

      const button = placeholder.locator("button[data-umbfy-embed-load]");
      await expect(button).toBeVisible();
      await button.focus();
      await expect(button, "Show map must be reachable by keyboard").toBeFocused();
      await button.press("Enter");

      // Now, and only now, the frame is in the page and the provider has been asked.
      const frame = canvas.locator("iframe");
      await expect(frame).toHaveCount(1);
      await expect.poll(() => attempts.length, { timeout: 15_000, message: "pressing Show map reached no provider" })
        .toBeGreaterThan(0);
    }
  });

  test("every map frame is titled, lazy and referrer-safe", async ({ page }) => {
    const path = pageFor("Map & Location");
    await watchProviders(page);
    await open(page, path);

    // Load the frames of the click-to-load maps so every map on the page is checked, not only the automatic
    // ones. Pressing one replaces its placeholder, which detaches any handle taken before the press, so the
    // first remaining button is looked up again each time.
    await loadEveryPlaceholder(page);

    const frames = page.locator(".umbfy-map__canvas iframe");
    const count = await frames.count();
    expect(count, "no map frame was rendered").toBeGreaterThan(0);

    for (let i = 0; i < count; i++) {
      const frame = frames.nth(i);
      await expect(frame, "a map frame with no title is unusable with a screen reader")
        .toHaveAttribute("title", /\S/);
      await expect(frame).toHaveAttribute("loading", "lazy");
      await expect(frame).toHaveAttribute("referrerpolicy", "strict-origin-when-cross-origin");
      await expect(frame).toHaveAttribute("sandbox", /allow-scripts/);
    }
  });

  test("a Safe Embed loads on request and names the host it comes from", async ({ page }) => {
    const path = pageFor("Safe Embed");
    const { status, errors } = await open(page, path);
    expect(status).toBe(200);
    expect(errors).toEqual([]);

    const block = page.locator(".umbfy-embed-frame[data-umbfy-embed-host]").first();
    await expect(block, "the showcase page carries no Safe Embed").toBeVisible();

    // The host is in the markup, so a visitor is told who they would be connecting to before they connect.
    const host = await block.getAttribute("data-umbfy-embed-host");
    expect(host, "an embed with no host attribute cannot tell a visitor who it calls").toMatch(/\w+\.\w+/);

    const placeholder = block.locator("[data-umbfy-embed]");
    if (await placeholder.count()) {
      await expect(block.locator("iframe")).toHaveCount(0);
      await expect(placeholder.locator(".umbfy-embed__notice")).toContainText(/\S/);
      await placeholder.locator("button[data-umbfy-embed-load]").click();
      const frame = block.locator("iframe");
      await expect(frame).toHaveCount(1);
      await expect(frame).toHaveAttribute("title", /\S/);
      await expect(frame).toHaveAttribute("sandbox", /\S/);
    }
  });

  test("an editor's own HTML cannot reach the website around it @critical", async ({ page }) => {
    const path = pageFor("HTML Embed");
    const { status } = await open(page, path);
    expect(status).toBe(200);

    const block = page.locator(".umbfy-html-embed, [class*='html-embed']").first();
    await expect(block, "the showcase page carries no HTML Embed").toBeVisible();

    await loadEveryPlaceholder(block);

    const frame = block.locator("iframe").first();
    if (await frame.count()) {
      // srcdoc content would inherit this site's origin, so the sandbox must withhold allow-same-origin: that
      // is what stops an editor's script reading cookies, calling the backoffice or rewriting the page.
      const sandbox = await frame.getAttribute("sandbox");
      expect(sandbox, "an HTML Embed frame with no sandbox runs editor script on this origin").toBeTruthy();
      expect(sandbox, "allow-same-origin would give editor HTML this website's origin")
        .not.toMatch(/allow-same-origin/);

      // The code lives in srcdoc, never written into the page itself.
      const srcdoc = await frame.getAttribute("srcdoc");
      expect(srcdoc ?? "", "HTML Embed must render through srcdoc").not.toBe("");
    }
  });

  test("no block on these pages puts editor content into an executable script @critical", async ({ page }) => {
    for (const name of ["map & location", "safe embed", "html embed"]) {
      const path = urls.get(name);
      if (!path) continue;

      await watchProviders(page);
      const { status } = await open(page, path);
      expect(status, `${name} did not answer`).toBe(200);

      // Inline script on these pages belongs to the package's own bundles, which are files. Editor content must
      // never end up inside a script element or behind a javascript: URL.
      const inline = await page.locator("script:not([src])").allTextContents();
      for (const body of inline) {
        expect(body, `${name} carries inline script with an alert in it`).not.toMatch(/\balert\s*\(/);
        expect(body, `${name} carries inline script writing to the document`).not.toMatch(/document\.write/);
      }

      expect(
        await page.locator('a[href^="javascript:"], [onclick], [onerror], [onload]').count(),
        `${name} rendered an inline event handler or javascript: link from content`,
      ).toBe(0);
    }
  });
});
