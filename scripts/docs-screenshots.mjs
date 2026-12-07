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


// Environment Manager registers its section unconditionally but, unlike Hub (see
// HubSectionAccessHandler, which grants itself to the Administrators group once after install), does
// not grant itself. On a fresh install the section is absent from the navigation and every one of its
// routes renders an empty page - which looks exactly like a successful capture. This checks for the
// section first so that gap is reported instead of producing blank images.
//
// Remedy, as docs/environment-manager/installation.md describes it:
//   Users > Groups > Administrators > Sections > tick Environment Manager > Save
async function sectionIsAvailable(label) {
  return page
    .evaluate((wanted) => {
      const seen = [];
      const walk = (root, depth = 0) => {
        if (depth > 8) return;
        for (const el of root.querySelectorAll?.("*") ?? []) {
          const t = (el.getAttribute?.("label") || "").trim();
          if (t) seen.push(t);
          if (el.shadowRoot) walk(el.shadowRoot, depth + 1);
        }
      };
      walk(document);
      return seen.some((t) => t.toLowerCase() === wanted.toLowerCase());
    }, label)
    .catch(() => false);
}


// Environment Manager registers its section unconditionally but, unlike Hub (see
// HubSectionAccessHandler), does not grant itself to the Administrators group. On a fresh install the
// section is therefore invisible and its routes render blank. This performs the grant the installation
// docs describe - Users > Groups > Administrators > Sections - so those pages can be captured at all.
// Returns true when the section is available afterwards.
async function grantSectionToAdministrators(sectionLabel, shotDir) {
  try {
    await page.goto(`${base}/umbraco/section/user-management/view/user-groups`, { waitUntil: "commit" });
    await page.waitForTimeout(4000);

    const group = page.getByText(/^Administrators$/i).first();
    if (!(await group.isVisible({ timeout: 15_000 }).catch(() => false))) return false;
    await group.click();
    await page.waitForTimeout(4000);

    // The sections picker is behind an add/choose control on the group's workspace.
    const add = page
      .getByRole("button", { name: /add|choose|select/i })
      .first();
    if (await add.isVisible({ timeout: 8000 }).catch(() => false)) {
      await add.click();
      await page.waitForTimeout(2500);
    }

    const entry = page.getByText(new RegExp(sectionLabel, "i")).first();
    if (!(await entry.isVisible({ timeout: 8000 }).catch(() => false))) return false;
    await entry.click();
    await page.waitForTimeout(1500);

    for (const name of [/submit/i, /choose/i, /^save$/i]) {
      const b = page.getByRole("button", { name }).first();
      if (await b.isVisible({ timeout: 4000 }).catch(() => false)) {
        await b.click();
        await page.waitForTimeout(2500);
      }
    }

    if (shotDir) {
      mkdirSync(shotDir, { recursive: true });
      await page.screenshot({ path: join(shotDir, "grant-section-to-user-group.png") });
    }
    return true;
  } catch {
    return false;
  }
}

await login();
// Record the section menu once: it is the "where to find it" shot every package page wants.
mkdirSync(join(out, "_shared"), { recursive: true });
await page.screenshot({ path: join(out, "_shared", "backoffice-sections.png") });

// Environment Manager's routes render blank unless its section is granted, so check before capturing.
let skipEnvironmentManager = false;
if (!only.length || only.includes("environment-manager")) {
  if (!(await sectionIsAvailable("Environment Manager"))) {
    skipEnvironmentManager = true;
    console.error(
      "SKIP environment-manager: its section is not in the navigation, so every route would capture\n" +
        "      an empty page. Grant it first - Users > Groups > Administrators > Sections >\n" +
        "      tick Environment Manager > Save - then re-run.",
    );
  }
}

for (const pkg of PACKAGES) {
  if (only.length && !only.includes(pkg.folder)) continue;
  if (pkg.folder === "environment-manager" && skipEnvironmentManager) {
    report.skipped = (report.skipped ?? []).concat(pkg.shots.map((sh) => `${pkg.folder}/${sh.name}`));
    continue;
  }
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
const skipped = report.skipped?.length ?? 0;
console.log(
  `\n${report.captured.length} captured, ${report.failed.length} failed` +
    (skipped ? `, ${skipped} skipped` : "") +
    ` -> ${out}`,
);
process.exit(report.failed.length || (report.skipped?.length ?? 0) ? 1 : 0);
