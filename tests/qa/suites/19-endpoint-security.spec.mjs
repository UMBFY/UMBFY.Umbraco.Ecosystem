import { test, expect } from "@playwright/test";
import { backofficeOrigin } from "../lib/backoffice.mjs";
import { siteOrigin } from "../lib/site.mjs";

/**
 * V1 issue #268, security gate — measured against a running host rather than read off the source.
 *
 * Nothing in this suite signs in: each test gets its own browser context, so every request below is the one
 * an anonymous visitor (or a script pointed at the site) can make. Two surfaces are checked:
 *
 *   the backoffice API this package adds — every route must refuse an unauthenticated caller;
 *   the endpoints that are public on purpose — the theme assets, the two form posts and the OAuth callback —
 *   which must hold their guards and serve nothing outside what they are for.
 *
 * `Sk268ApiSurfaceTests` is the other half: it holds the inventory, so a new endpoint cannot be added without
 * stating what guards it.
 */
const MANAGEMENT = [
  "umbfy/starter-kit/components/catalog",
  "umbfy/starter-kit/design/palette",
  "umbfy/starter-kit/getting-started",
  "umbfy/starter-kit/instagram/status",
  "umbfy/starter-kit/licensing",
  "umbfy/starter-kit/marketing/providers",
  "umbfy/starter-kit/property-editors/catalog",
  "umbfy/starter-kit/theme-designer/options",
  "umbfy/starter-kit/themes",
  "umbfy/starter-kit/starter-sites",
  "umbfy/starter-kit/starter-sites/submissions",
  "umbfy/starter-kit/starter-sites/submissions/export",
];

/** Paths that must never serve a file: a store is addressed by name, not by walking out of it. */
const TRAVERSAL = [
  "/assets/umbfy/themes/..%2F..%2Fappsettings.json",
  "/assets/umbfy/themes/%2e%2e%2f%2e%2e%2fweb.config",
  "/assets/umbfy/themes/umbraco%5CData%5CUmbraco.sqlite.db",
  "/assets/umbfy/fonts/..%2F..%2Fappsettings.json",
  "/assets/umbfy/fonts/theme.css",
];

test.describe("Endpoint security (#268)", () => {
  test("no management endpoint of this package answers an unauthenticated caller @critical", async ({ request }) => {
    const refused = [];
    for (const route of MANAGEMENT) {
      const response = await request.get(`${backofficeOrigin()}/umbraco/management/api/v1/${route}`, {
        failOnStatusCode: false,
      });
      refused.push([route, response.status()]);
    }

    // 401 is the right answer; 403 is accepted (a policy that refuses before it asks who you are). Anything
    // that answers 200 — or 500, which means it ran — is a hole.
    for (const [route, status] of refused) {
      expect([401, 403], `${route} answered ${status} without a token`).toContain(status);
    }
  });

  test("the theme asset store serves nothing outside itself", async ({ request }) => {
    for (const path of TRAVERSAL) {
      const response = await request.get(`${siteOrigin()}${path}`, { failOnStatusCode: false, maxRedirects: 0 });
      expect([404, 400], `${path} answered ${response.status()}`).toContain(response.status());
    }
  });

  test("the theme stylesheet itself is served, immutable and not sniffable", async ({ page, request }) => {
    await page.goto(`${siteOrigin()}/`, { waitUntil: "domcontentloaded" });
    const href = await page.locator('link[rel="stylesheet"][href*="/assets/umbfy/themes/"]').first().getAttribute("href");
    expect(href, "the page links no theme stylesheet, so this gate cannot measure one").toBeTruthy();

    const response = await request.get(new URL(href, siteOrigin()).toString(), { failOnStatusCode: false });
    expect(response.status()).toBe(200);
    const headers = response.headers();
    expect(headers["cache-control"]).toContain("immutable");
    expect(headers["x-content-type-options"]).toBe("nosniff");
    expect(headers["content-type"]).toContain("text/css");
  });

  test("a form post without the anti-forgery token is refused", async ({ page, request }) => {
    // The endpoints are read off the rendered page, so this follows what the site actually posts to.
    await page.goto(`${siteOrigin()}/contact/`, { waitUntil: "domcontentloaded" });
    const actions = await page.locator("form[method='post'], form:not([method])").evaluateAll((forms) =>
      forms.map((f) => f.getAttribute("action")).filter((a) => a && a.startsWith("/")));
    expect(actions.length, "no form on the contact page to test").toBeGreaterThan(0);

    for (const action of new Set(actions)) {
      const response = await request.post(`${siteOrigin()}${action}`, {
        failOnStatusCode: false,
        maxRedirects: 0,
        form: { name: "QA", email: "qa@example.test", message: "no token" },
      });
      expect(
        response.status(),
        `${action} accepted a post with no anti-forgery token (${response.status()})`,
      ).not.toBe(200);
      expect([400, 403, 422], `${action} answered ${response.status()}`).toContain(response.status());
    }
  });

  test("the Instagram OAuth callback refuses a code it did not ask for", async ({ request }) => {
    const response = await request.get(
      `${siteOrigin()}/umbraco/umbfy/instagram/callback?code=fake-authorization-code&state=not-a-state-we-issued`,
      { failOnStatusCode: false, maxRedirects: 0 },
    );
    // Whatever it answers, it must not be a server error (which would mean it tried) and must not be a 200
    // page reporting success. A refusal or a redirect back into the backoffice with an error is correct.
    expect(response.status(), "the callback raised a server error on a forged state").toBeLessThan(500);
    if (response.status() === 200) {
      const body = (await response.text()).toLowerCase();
      expect(body).not.toContain("connected");
    }
  });
});
