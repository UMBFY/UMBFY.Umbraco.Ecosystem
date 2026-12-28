import { defineConfig } from "@playwright/test";

const evidence = process.env.UMBFY_CI_EVIDENCE;
if (!evidence) {
  throw new Error("UMBFY_CI_EVIDENCE is required. Refusing to write screenshots to an implicit directory.");
}

const baseURL = process.env.UMBFY_CI_BASE_URL;
if (!baseURL) {
  throw new Error("UMBFY_CI_BASE_URL is required.");
}

export default defineConfig({
  testDir: "./specs",
  outputDir: `${evidence}/test-results`,
  timeout: 180_000,
  expect: { timeout: 30_000 },
  fullyParallel: false,
  workers: 1,
  retries: 0,
  reporter: [
    ["list"],
    ["html", { open: "never", outputFolder: `${evidence}/playwright-report` }],
    ["json", { outputFile: `${evidence}/test-results/playwright.json` }],
  ],
  use: {
    baseURL,
    headless: true,
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
    video: "off",
    viewport: { width: 1440, height: 900 },
    ignoreHTTPSErrors: true,
  },
  projects: [
    { name: "chromium-frontend", testMatch: /frontend\.spec\.ts/, use: { browserName: "chromium" } },
    {
      name: "chromium-backoffice",
      testMatch: /backoffice\.spec\.ts/,
      dependencies: ["chromium-frontend"],
      use: { browserName: "chromium" },
    },
    {
      name: "chromium-content-studio",
      testMatch: /content-studio.*\.spec\.ts/,
      use: { browserName: "chromium" },
    },
  ],
});
