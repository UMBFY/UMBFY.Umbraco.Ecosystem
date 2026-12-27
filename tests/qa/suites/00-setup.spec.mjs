import { test, expect } from "@playwright/test";
import { signIn, ensureSiteUnderTest, assertDisposable } from "../lib/backoffice.mjs";

/**
 * A deterministic delayed-navigation surrogate for the sign-in helper. It keeps the
 * password as a boolean, never stores or logs it, and issues no network requests.
 * The browser journey below still uses real authentication on the disposable host.
 */
function pendingLoginPage({ fail = false } = {}) {
  let passwordPresent = false;
  let userName = "";
  let requestListener;
  let requestWaiter;
  const origin = "http://fixture.umbfy.test";
  const passwordField = {
    first: () => passwordField,
    fill: async (value) => { passwordPresent = Boolean(value); },
    // Only ever compared, never returned: an empty value or a placeholder that is not the password.
    inputValue: async () => (passwordPresent ? undefined : ""),
    press: async () => {
      const request = { method: () => "POST", url: () => origin + "/umbraco/login", headers: () => ({}) };
      expect(passwordPresent).toBe(true);
      if (requestWaiter.predicate(request)) requestWaiter.resolve(request);
    },
  };
  const page = {
    goto: async () => {},
    url: () => origin + "/umbraco/login",
    on: (event, listener) => { if (event === "request") requestListener = listener; },
    locator: (selector) => selector.includes("#password-input")
      ? passwordField
      : { first: () => ({ fill: async (value) => { userName = value; }, inputValue: async () => userName }) },
    waitForRequest: (predicate) => new Promise(resolve => { requestWaiter = { predicate, resolve }; }),
    waitForURL: async (_url, options) => {
      // The form is still mounted while the login request is in flight.
      expect(passwordPresent, "password input cleared before authentication completed").toBe(true);
      expect(options.waitUntil).toBe("domcontentloaded");
      if (fail) throw new Error("Simulated login navigation failure");
      passwordPresent = false; // Navigation removes the form.
      requestListener({
        url: () => origin + "/umbraco/management/api/v1/fixture",
        headers: () => ({ authorization: "Bearer synthetic-fixture" }),
      });
    },
  };
  return { page, hasPassword: () => passwordPresent };
}

test("QA login helper preserves the form through authenticated navigation", async () => {
  const fixture = pendingLoginPage();
  await signIn(fixture.page);
  expect(fixture.hasPassword()).toBe(false);
});

test("QA login helper clears the form before failure evidence", async () => {
  const fixture = pendingLoginPage({ fail: true });
  await expect(signIn(fixture.page, { timeout: 3_000 })).rejects.toThrow("Simulated login navigation failure");
  expect(fixture.hasPassword()).toBe(false);
});

/**
 * Puts the website into a known state once per run: the Component Showcase as the generator builds it now.
 * The installer is additive on purpose and never rewrites a page it made, so a run that only installed would
 * test whatever an earlier run left behind.
 */
test("the website carries a freshly generated Component Showcase", async ({ page }) => {
  // Removing and regenerating forty-odd pages is minutes of work on the SQLite development host.
  test.setTimeout(1_800_000);
  const { api } = await signIn(page);
  const site = await ensureSiteUnderTest(api);

  // This is the only step in the pipeline that deletes content. It never runs against a website the run does
  // not own unless the person running it named that website.
  assertDisposable(site);

  const removed = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "DELETE" });
  expect(removed.ok, JSON.stringify(removed.body)).toBe(true);

  // Removing forty-odd pages leaves Umbraco rebuilding its caches. On SQLite, installing into that leaves the
  // writer waiting on a locked database, so wait for the removal to settle before installing again.
  await expect.poll(
    async () => (await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`)).body?.installed,
    { timeout: 120_000, message: "the showcase was never reported as removed" },
  ).toBe(false);

  // No retry on "database is locked": the Starter Kit makes Umbraco's relations update start as the writer on SQLite
  // (SqliteWriterFirstRelations), so a lock here is a regression to see, not one to wait out.
  const installed = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "POST" });
  expect(installed.ok, JSON.stringify(installed.body)).toBe(true);
  expect(installed.body.success, JSON.stringify(installed.body)).not.toBe(false);
  expect(installed.body.warnings, "an install that warns is an install that dropped content").toEqual([]);

  const status = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`);
  expect(status.body.installed).toBe(true);
  expect(status.body.missingPages).toBe(0);
});
