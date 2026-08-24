import { defineConfig } from "@playwright/test";

const baseURL = process.env.UMBFY_BACKOFFICE_URL ?? "https://localhost:44300/umbraco";

export default defineConfig({
  testDir: "./specs",
  outputDir: "../../../../artifacts/visual-validation/MediaOrder/test-results",
  timeout: 120_000,
  expect: {
    timeout: 15_000,
  },
  use: {
    baseURL,
    trace: "retain-on-failure",
    screenshot: "only-on-failure",
    viewport: { width: 1440, height: 900 },
    ignoreHTTPSErrors: true,
  },
  reporter: [["list"], ["html", { open: "never", outputFolder: "../../../../artifacts/visual-validation/MediaOrder/report" }]],
});
