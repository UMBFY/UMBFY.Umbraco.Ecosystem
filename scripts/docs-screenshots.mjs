// Documentation screenshots: drives the validation host's backoffice and captures the states
// docs/shared/screenshot-guide.md asks for, unattended, into one folder per package.
//
//   UMBFY_BO_USER=admin@local.test UMBFY_BO_PASSWORD='…' \
//     node scripts/docs-screenshots.mjs --base https://localhost:44372 --out artifacts/docs-screenshots
//
// --base      backoffice URL (default https://localhost:44372).
// --out       output root (default artifacts/docs-screenshots).
// --only      comma-separated package folders to capture, e.g. "hub,content-guard".
// --scale     deviceScaleFactor (default 2 — these are read by people).
//
// PLAYWRIGHT_CHROMIUM_PATH overrides the browser executable (default /opt/pw-browsers/chromium).
//
// Credentials come from the environment and are never written to the output or the log.
// Writes <out>/<package>/<shot>.png plus <out>/report.json. Exit 1 if any shot fails.
import { createRequire } from "module";
import { mkdirSync, writeFileSync } from "fs";
import { join } from "path";

const require = createRequire(import.meta.url);
const { chromium } = (() => {
  try { return require("playwright"); } catch { return createRequire("/opt/node22/lib/node_modules/")("playwright"); }
})();

const arg = (n, d) => { const i = process.argv.indexOf(`--${n}`); return i > 0 ? process.argv[i + 1] : d; };
const base = arg("base", "https://localhost:44372").replace(/\/$/, "");
const out = arg("out", "artifacts/docs-screenshots");
const only = arg("only", "").split(",").map((s) => s.trim()).filter(Boolean);
const scale = Number(arg("scale", "2"));
const user = process.env.UMBFY_BO_USER;
const password = process.env.UMBFY_BO_PASSWORD;

if (!user || !password) {
  console.error("Set UMBFY_BO_USER and UMBFY_BO_PASSWORD. They are read from the environment and never logged.");
  process.exit(2);
}

// A shot is a destination plus the states to capture there. `go` navigates; `shots` capture.
const PACKAGES = [
  {
    folder: "hub",
    shots: [
      { name: "dashboard", path: "/umbraco/section/umbfy/view/overview", wait: 2500 },
      { name: "packages", path: "/umbraco/section/umbfy/view/packages", wait: 2500 },
      { name: "configuration", path: "/umbraco/section/umbfy/view/configuration", wait: 2500 },
      { name: "support", path: "/umbraco/section/umbfy/view/support", wait: 2500 },
    ],
  },
  {
    folder: "media-order",
    shots: [
      { name: "browse-toolbar", path: "/umbraco/section/media", wait: 3000 },
      { name: "collections", path: "/umbraco/section/media/view/umbfy-collections", wait: 3000 },
      { name: "insights", path: "/umbraco/section/media/view/umbfy-insights", wait: 3000 },
    ],
  },
  {
    folder: "environment-manager",
    shots: [
      { name: "overview", path: "/umbraco/section/environment-manager/view/overview", wait: 2500 },
      { name: "environments", path: "/umbraco/section/environment-manager/view/environments", wait: 2500 },
      { name: "sync-deploy", path: "/umbraco/section/environment-manager/view/sync-deploy", wait: 2500 },
      { name: "activity", path: "/umbraco/section/environment-manager/view/activity", wait: 2500 },
      { name: "settings", path: "/umbraco/section/environment-manager/view/settings", wait: 2500 },
    ],
  },
  {
    folder: "content-guard",
    shots: [
      { name: "content-health", path: "/umbraco/section/settings/view/umbfy-content-guard-dashboard", wait: 3000 },
    ],
  },
];

const report = { base, captured: [], failed: [] };

// This repo pins its own @playwright/test, so the bundled browser download is not the one
// present on CI/containers. PLAYWRIGHT_CHROMIUM_PATH (or the standard install path) wins.
const executablePath = process.env.PLAYWRIGHT_CHROMIUM_PATH || "/opt/pw-browsers/chromium";
const browser = await chromium.launch({
  executablePath,
  args: ["--headless", "--no-sandbox"],
});
const context = await browser.newContext({
  viewport: { width: 1600, height: 1000 },
  deviceScaleFactor: scale,
  ignoreHTTPSErrors: true,
});
const page = await context.newPage();

async function waitForUrl(test, timeoutMs, label) {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    if (test(page.url())) return true;
    await page.waitForTimeout(1000);
  }
  throw new Error(`timed out waiting for ${label}; url is ${page.url()}`);
}

// The backoffice bootstraps through an OAuth redirect chain, so locator auto-waiting can block on a
// navigation that never settles. Poll the URL instead. Landing on a /umbraco/section/ route is the
// signal that the token exchange succeeded and the SPA has routed.
async function backofficeReady(timeoutMs) {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    if (/\/umbraco\/section\//.test(page.url())) {
      await page.waitForTimeout(4000); // let the shell paint
      return true;
    }
    await page.waitForTimeout(2000);
  }
  return false;
}

// Guard: a login form on screen means we are not signed in, whatever the URL says.
async function assertNotLoginScreen(where) {
  const onLogin = await page
    .getByRole("button", { name: /login|log in|sign in/i })
    .first()
    .isVisible({ timeout: 2000 })
    .catch(() => false);
  if (onLogin) throw new Error(`login screen is showing at ${where} - refusing to capture it`);
}

async function login() {
  await page.goto(`${base}/umbraco`, { waitUntil: "commit" });
  await waitForUrl((u) => /\/umbraco\/login/.test(u), 90_000, "the login page");
  await page.waitForTimeout(3000);

  await page.getByLabel(/e-?mail|username/i).first().fill(user);
  await page.getByLabel(/password/i).first().fill(password);
  await page.getByRole("button", { name: /login|log in|sign in/i }).first().click();

  if (!(await backofficeReady(180_000))) {
    throw new Error(`signed in but never reached a backoffice section (url ${page.url()})`);
  }
  await assertNotLoginScreen("sign-in");
}

await login();
// Record the section menu once: it is the "where to find it" shot every package page wants.
mkdirSync(join(out, "_shared"), { recursive: true });
await page.screenshot({ path: join(out, "_shared", "backoffice-sections.png") });

for (const pkg of PACKAGES) {
  if (only.length && !only.includes(pkg.folder)) continue;
  const dir = join(out, pkg.folder);
  mkdirSync(dir, { recursive: true });
  for (const shot of pkg.shots) {
    const id = `${pkg.folder}/${shot.name}`;
    try {
      await page.goto(`${base}${shot.path}`, { waitUntil: "domcontentloaded", timeout: 60_000 });
      await page.waitForTimeout(shot.wait ?? 2500);
      await assertNotLoginScreen(id);
      await page.screenshot({ path: join(dir, `${shot.name}.png`) });
      report.captured.push({ id, path: shot.path });
      console.log(`captured ${id}`);
    } catch (err) {
      report.failed.push({ id, path: shot.path, error: String(err).split("\n")[0] });
      console.error(`FAILED   ${id}: ${String(err).split("\n")[0]}`);
    }
  }
}

await browser.close();
mkdirSync(out, { recursive: true });
writeFileSync(join(out, "report.json"), JSON.stringify(report, null, 2));
console.log(`\n${report.captured.length} captured, ${report.failed.length} failed -> ${out}`);
process.exit(report.failed.length ? 1 : 0);
