import { defineConfig } from "@playwright/test";

const baseURL = process.env.UMBFY_CI_BASE_URL;
const evidence = process.env.UMBFY_CI_EVIDENCE;
if (!baseURL || !evidence) throw new Error("A disposable CI host and evidence directory are required.");
const origin = new URL(baseURL);
if (origin.hostname !== "127.0.0.1" && origin.hostname !== "localhost")
  throw new Error("Inqivo browser validation requires a loopback disposable host.");

export default defineConfig({
  testDir: "./specs",
  testMatch: "inqivo-overview.spec.ts",
  outputDir: `${evidence}/test-results`,
  timeout: 180_000,
  expect: { timeout: 30_000 },
  workers: 1,
  retries: 0,
  forbidOnly: true,
  reporter: [["list"], ["json", { outputFile: `${evidence}/summary/inqivo-results.json` }]],
  // Evidence is captured only after successful backoffice authentication and assertions.
  use: {
    baseURL, browserName: "chromium", headless: true, trace: "off",
    screenshot: "off", video: "off", viewport: { width: 1440, height: 900 },
  },
});
