import { defineConfig } from "@playwright/test";

const baseURL = process.env.UMBFY_PROPERTY_RULES_BASE_URL;
if (!baseURL) {
  throw new Error(
    "UMBFY_PROPERTY_RULES_BASE_URL is required, e.g. https://localhost:44372. " +
      "This suite runs against a host you started; it does not start one for you.",
  );
}

export default defineConfig({
  testDir: "./specs",
  // Each spec provisions and edits the same content node, so they must not race.
  fullyParallel: false,
  workers: 1,
  retries: 0,
  timeout: 240_000,
  expect: { timeout: 30_000 },
  reporter: [["list"]],
  use: {
    baseURL,
    headless: true,
    // The validation host serves a development certificate; OpenIddict refuses plain HTTP.
    ignoreHTTPSErrors: true,
    viewport: { width: 1680, height: 1050 },
    trace: "off",
    screenshot: "only-on-failure",
    video: "off",
    launchOptions: {
      args: ["--no-sandbox"],
      // Some environments ship a Chromium that Playwright's own download step did not
      // place: point UMBFY_PLAYWRIGHT_CHROMIUM at it rather than downloading a second one.
      ...(process.env.UMBFY_PLAYWRIGHT_CHROMIUM
        ? { executablePath: process.env.UMBFY_PLAYWRIGHT_CHROMIUM }
        : {}),
    },
  },
});
