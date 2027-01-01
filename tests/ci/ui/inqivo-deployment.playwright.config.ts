import { defineConfig } from "@playwright/test";
import browserConfig from "./inqivo.playwright.config.js";

const evidence = process.env.UMBFY_CI_EVIDENCE;
if (!evidence) throw new Error("A disposable deployment evidence directory is required.");

export default defineConfig({
  ...browserConfig,
  testMatch: "inqivo-deployment.spec.ts",
  outputDir: `${evidence}/test-results/deployment`,
  timeout: 420_000,
  reporter: [["list"], ["json", { outputFile: `${evidence}/summary/inqivo-deployment-results.json` }]],
});
