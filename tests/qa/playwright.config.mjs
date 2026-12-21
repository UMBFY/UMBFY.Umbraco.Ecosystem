// UMBFY Starter Kit — browser QA pipeline (V1 Phase 4).
//
//   UMBFY_BO_USER=... UMBFY_BO_PASSWORD=... \
//   npx playwright test --config tests/qa/playwright.config.mjs
//
// Two addresses, because a Starter Kit website is reached by its own host name while the backoffice answers
// on the host the application listens on:
//   UMBFY_QA_SITE        front end of the website under test   (default https://qa-blank.test:44372)
//   UMBFY_QA_BACKOFFICE  backoffice origin                     (default https://localhost:44372)
//
// Projects: Chromium at the three viewports every acceptance case is checked at, plus Firefox and WebKit for
// the critical journeys. A browser the machine does not have fails the run with that as its reason; it is never
// counted as a pass, so a machine with Chromium alone states so:
//   UMBFY_QA_BROWSERS=chromium   leave the Firefox and WebKit projects out of this run (default: all three)
import { defineConfig, devices } from "@playwright/test";
import { existsSync } from "node:fs";

const site = process.env.UMBFY_QA_SITE ?? "https://qa-blank.test:44372";
const host = new URL(site).hostname;
const chromiumPath = process.env.PLAYWRIGHT_CHROMIUM_PATH ?? "/opt/pw-browsers/chromium";

/** Which engines this machine has. Naming them is how a Chromium-only machine avoids a run it cannot finish. */
const browsers = new Set((process.env.UMBFY_QA_BROWSERS ?? "chromium,firefox,webkit")
  .split(",")
  .map((b) => b.trim().toLowerCase())
  .filter(Boolean));

/** The site's host name is not in DNS on a test machine; map it to the loopback the host listens on. */
const chromiumArgs = [
  "--no-sandbox",
  "--no-proxy-server",
  `--host-resolver-rules=MAP ${host} 127.0.0.1`,
];

const shared = {
  baseURL: site,
  ignoreHTTPSErrors: true,
  trace: "off",
  screenshot: "only-on-failure",
  video: "off",
};

const chromium = (name, viewport) => ({
  name,
  // Every viewport project runs against the same website, so the state it needs is prepared once.
  dependencies: ["setup"],
  testIgnore: /00-setup\.spec\.mjs/,
  use: {
    ...shared,
    ...devices["Desktop Chrome"],
    viewport,
    launchOptions: {
      args: chromiumArgs,
      ...(existsSync(chromiumPath) ? { executablePath: chromiumPath } : {}),
    },
  },
});

export default defineConfig({
  testDir: "./suites",
  outputDir: "../../artifacts/starter-kit/qa/output",
  snapshotDir: "./baselines",
  // Playwright names a baseline after its project and platform, so Linux and Windows keep separate sets: the
  // same page rasterises different pixels on each, and comparing across them would fail on fonts alone. Only
  // Linux baselines are committed so far, so 15-visual-regression reports the platforms that have none rather
  // than inventing them (see docs/packages/StarterKit/QA-PIPELINE.md).
  // A baseline is only ever written on purpose: run with --update-snapshots after looking at the diff, and
  // commit it. CI writes none at all — not a changed one, and not a missing one either, because a baseline
  // created by the run it is meant to check proves nothing.
  updateSnapshots: process.env.CI ? "none" : "missing",
  fullyParallel: false,
  workers: 1,
  forbidOnly: Boolean(process.env.CI),
  retries: 0,
  reporter: [
    ["list"],
    ["html", { outputFolder: "../../artifacts/starter-kit/qa/html", open: "never" }],
    ["json", { outputFile: "../../artifacts/starter-kit/qa/results.json" }],
  ],
  expect: {
    timeout: 15_000,
    toHaveScreenshot: { maxDiffPixelRatio: 0.01, animations: "disabled", caret: "hide" },
  },
  timeout: 120_000,
  projects: [
    {
      name: "setup",
      testMatch: /00-setup\.spec\.mjs/,
      use: {
        ...shared,
        ...devices["Desktop Chrome"],
        launchOptions: {
          args: chromiumArgs,
          ...(existsSync(chromiumPath) ? { executablePath: chromiumPath } : {}),
        },
      },
    },
    chromium("desktop-1440", { width: 1440, height: 900 }),
    chromium("tablet-768", { width: 768, height: 1024 }),
    chromium("phone-390", { width: 390, height: 844 }),
    ...(browsers.has("firefox")
      ? [{ name: "firefox-critical", grep: /@critical/, dependencies: ["setup"], testIgnore: /00-setup\.spec\.mjs/, use: { ...shared, ...devices["Desktop Firefox"] } }]
      : []),
    ...(browsers.has("webkit")
      ? [{ name: "webkit-critical", grep: /@critical/, dependencies: ["setup"], testIgnore: /00-setup\.spec\.mjs/, use: { ...shared, ...devices["Desktop Safari"] } }]
      : []),
  ],
});
