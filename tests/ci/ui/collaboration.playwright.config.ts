import { defineConfig } from "@playwright/test";
const baseURL = process.env.UMBFY_CI_BASE_URL;
const evidence = process.env.UMBFY_CI_EVIDENCE;
if (!baseURL || !evidence) throw new Error("A disposable CI host and evidence directory are required.");
export default defineConfig({
  testDir: "./specs",
  testMatch: "collaboration-discussions.spec.ts",
  outputDir: `${evidence}/test-results`,
  timeout: 180_000,
  expect: { timeout: 30_000 },
  workers: 1,
  retries: 0,
  reporter: "list",
  // Never retain login screenshots, browser traces, or authentication state.
  use: { baseURL, browserName: "chromium", headless: true, trace: "off",
    screenshot: "off", video: "off", viewport: { width: 1440, height: 900 } },
});
