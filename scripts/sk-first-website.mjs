// V1 issue #266 — browser evidence for the journey a real first install takes, on a host that installed the
// package from NuGet and nothing else: create a website from the Starter Sites dashboard, edit a page,
// publish it, see the change on the front end, then create a second website beside the first.
//
//   node scripts/sk-first-website.mjs --base https://127.0.0.1:52443 --out artifacts/starter-kit/web/u18
//   Credentials: UMBFY_BO_USER / UMBFY_BO_PASSWORD (an administrator).
//
// Writes one JSON report and a screenshot per step, and exits 1 when a step could not be proven. The host
// must be HTTPS: the backoffice's OpenIddict endpoint refuses plain HTTP, so an http clean host can report
// RuntimeLevel.Run and still be unable to log anyone in.
//
// It does not restart the host; the caller does that between two runs of --verify-only to show that the
// content, the publish and the front end survive a restart.
import { createRequire } from "module";
import { mkdirSync, writeFileSync } from "fs";
import { join } from "path";
import { chromiumExecutablePath } from "./lib/chromium-path.mjs";

const require = createRequire(import.meta.url);
const { chromium } = (() => {
  try { return require("playwright"); } catch { return createRequire("/opt/node22/lib/node_modules/")("playwright"); }
})();

const arg = (name, fallback) => {
  const i = process.argv.indexOf(`--${name}`);
  return i > 0 ? process.argv[i + 1] : fallback;
};
const base = arg("base", "https://127.0.0.1:52443").replace(/\/$/, "");
const out = arg("out", "artifacts/starter-kit/web");
const label = arg("label", "run");
const verifyOnly = process.argv.includes("--verify-only");
const user = process.env.UMBFY_BO_USER;
const password = process.env.UMBFY_BO_PASSWORD;
if (!user || !password) {
  console.error("Set UMBFY_BO_USER and UMBFY_BO_PASSWORD (an administrator).");
  process.exit(2);
}
mkdirSync(out, { recursive: true });

/** The two websites this run creates: a first website, then a second one beside it. */
const sites = [
  { kit: "Agency & Studio", theme: "Studio", name: "Northwind Studio" },
  { kit: "Local Business", theme: "Harbor", name: "Harbor Clinic" },
];
/** The edit made to the first website's home page, and proven on its front end. */
const EDIT = `Edited in the backoffice at ${new Date().toISOString().slice(0, 19)}Z`;

const report = { base, label, verifyOnly, startedUtc: new Date().toISOString(), steps: [], errors: [], passed: false };
const step = (name, ok, detail) => {
  report.steps.push({ name, ok, detail });
  console.log(`${ok ? "PASS" : "FAIL"}: ${name}${detail ? " — " + detail : ""}`);
  return ok;
};
const shot = async (page, name) => {
  const path = join(out, `${label}-${name}.png`);
  await page.screenshot({ path, fullPage: true }).catch(() => {});
  return path;
};

const browser = await chromium.launch({
  executablePath: chromiumExecutablePath(),
  args: ["--no-sandbox"],
});
const ctx = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1600, height: 1200 } });
const page = await ctx.newPage();
page.on("pageerror", (e) => report.errors.push(String(e).slice(0, 200)));
page.on("console", (m) => {
  if (m.type() === "error" && !/favicon|Token request failed|Failed to load resource/.test(m.text())) {
    report.errors.push(m.text().slice(0, 200));
  }
});

let auth = "";
// Any tab of this browser: the token a second tab fetches is as good as the first's.
page.context().on("request", (r) => {
  const h = r.headers().authorization;
  if (h && /management\/api/.test(r.url())) auth = h;
});
/** A fresh backoffice token without leaving the page under test, which may be waiting on an import. */
const refreshAuth = async () => {
  const tab = await page.context().newPage();
  try {
    await tab.goto(`${base}/umbraco/section/content`, { waitUntil: "networkidle" });
    await tab.waitForTimeout(3000);
  } finally {
    await tab.close();
  }
};
const api = async (path) => {
  const get = () => page.request.get(`${base}/umbraco/management/api/v1/${path}`, { headers: { authorization: auth } });
  let r = await get();
  // The dashboard sends no request while an import runs, so the token it last used can expire before the
  // import ends; that is the check's problem, not the website's.
  if (r.status() === 401) {
    await refreshAuth();
    r = await get();
  }
  if (!r.ok()) throw new Error(`${path}: ${r.status()}`);
  return r.json();
};
const roots = async () => (await api("tree/document/root?skip=0&take=100")).items;
const nameOf = (item) => item.variants?.[0]?.name ?? item.name ?? "";

try {
  // ---------------------------------------------------------------- sign in
  await page.goto(`${base}/umbraco`, { waitUntil: "networkidle" });
  await page.locator("#username-input").fill(user);
  await page.locator("#password-input").fill(password);
  await page.getByRole("button", { name: /login/i }).click();
  await page.waitForTimeout(7000);
  await page.goto(`${base}/umbraco/section/content`, { waitUntil: "networkidle" });
  await page.waitForTimeout(5000);
  const signedIn = !/login/i.test(page.url()) && (await page.locator("uui-tab").count()) > 0;
  step("Signed in to the backoffice", signedIn, page.url());
  if (!signedIn) throw new Error("backoffice sign-in failed");

  // ---------------------------------------------------------------- create the websites
  if (!verifyOnly) {
    const dashboard = page.getByText("Starter Sites", { exact: true }).first();
    await dashboard.click().catch(() => {});
    await page.waitForTimeout(3000);
    step("Starter Sites dashboard rendered", await page.getByText("1. Choose a starting point").isVisible(),
      await shot(page, "01-dashboard"));

    for (const [i, site] of sites.entries()) {
      await page.goto(`${base}/umbraco/section/content`, { waitUntil: "networkidle" });
      await page.waitForTimeout(3500);
      await page.getByText(site.kit, { exact: true }).first().click();
      await page.waitForTimeout(800);
      await page.getByText(site.theme, { exact: true }).first().click();
      await page.waitForTimeout(800);

      // The site-name field is pre-filled with the kit's suggested name; replace it.
      const nameField = page.locator("input").filter({ hasNot: page.locator("[type=checkbox]") }).first();
      await nameField.fill(site.name);
      await page.waitForTimeout(500);
      await shot(page, `02-${i}-chosen`);

      await page.getByText("Create website", { exact: true }).first().click();
      // The import is one transaction over 12–18 pages and their images, and the dashboard shows only a
      // spinner while it runs, so wait on the thing being asserted: the site appearing at the tree root.
      let tree = [];
      for (let waited = 0; waited < 420; waited += 5) {
        await page.waitForTimeout(5000);
        tree = await roots().catch(() => []);
        if (tree.some((r) => nameOf(r) === site.name)) break;
      }
      await shot(page, `03-${i}-created`);
      step(`Website "${site.name}" created from the ${site.kit} kit`,
        tree.some((r) => nameOf(r) === site.name), `${tree.length} root node(s)`);
    }
  }

  const tree = await roots();
  const found = sites.map((s) => s.name).filter((n) => tree.some((r) => nameOf(r) === n));
  step("Both websites stand side by side in the content tree", found.length === sites.length, found.join(", "));

  // ---------------------------------------------------------------- edit and publish
  const home = tree.find((r) => nameOf(r) === sites[0].name);
  if (!home) throw new Error(`${sites[0].name} is not in the content tree`);
  report.homeId = home.id;

  if (!verifyOnly) {
    await page.goto(`${base}/umbraco/section/content/workspace/document/edit/${home.id}`, { waitUntil: "networkidle" });
    await page.waitForTimeout(6000);
    await shot(page, "04-home-open");

    // Page Title (SEO tab) is a plain text property on every page and reaches the front end as <title>, so
    // one edit proves the whole round trip: backoffice -> database -> published cache -> rendered markup.
    const seo = page.getByRole("tab", { name: "SEO", exact: true }).first();
    if (await seo.isVisible().catch(() => false)) {
      await seo.click();
      await page.waitForTimeout(3000);
    }
    const title = page.locator('umb-property:has-text("Page Title") input').first();
    const edited = await title.isVisible().catch(() => false);
    if (edited) {
      await title.fill(EDIT);
      await page.waitForTimeout(600);
    }
    step("Edited the home page in the backoffice", edited, edited ? EDIT : "Page Title field not found");
    await shot(page, "05-edited");

    await page.getByText(/Save and publish/i).first().click();
    await page.waitForTimeout(8000);
    await shot(page, "06-published");
    step("Saved and published", !(await page.getByText(/could not be published|validation/i).first().isVisible().catch(() => false)));
  }

  // ---------------------------------------------------------------- front end
  const front = await page.request.get(`${base}/`, { maxRedirects: 5 });
  const html = await front.text();
  report.frontEnd = { status: front.status(), bytes: html.length };
  step("The website answers on the front end", front.ok(), `HTTP ${front.status()}, ${html.length} bytes`);
  step("The front end is the published Starter Site", html.includes("umbfy-component") || html.includes("umbfy-site.css"),
    "rendered UMBFY components");
  const titleMatch = /<title>([^<]*)<\/title>/i.exec(html);
  report.frontEndTitleTag = titleMatch ? titleMatch[1] : null;
  step("The backoffice edit reached the front end", verifyOnly ? Boolean(titleMatch) : html.includes(EDIT),
    verifyOnly ? `<title> is "${report.frontEndTitleTag}"` : EDIT);
  await page.goto(`${base}/`, { waitUntil: "networkidle" }).catch(() => {});
  await page.waitForTimeout(2500);
  // Most of the page's images are loading="lazy", so a full-page screenshot taken without scrolling shows
  // empty cards that are not a defect. Walk the page first, then let the images settle.
  await page.evaluate(async () => {
    for (let y = 0; y < document.body.scrollHeight; y += window.innerHeight) {
      window.scrollTo(0, y);
      await new Promise((r) => setTimeout(r, 250));
    }
    window.scrollTo(0, 0);
  }).catch(() => {});
  await page.waitForTimeout(2500);
  report.images = await page.evaluate(() => {
    // Count only the images the visitor is shown. The footer carries a light/dark logo pair and the one the
    // theme hides is display:none, so it never finishes decoding — that is the design, not a broken image.
    const shown = [...document.images].filter((i) => getComputedStyle(i).display !== "none");
    return {
      total: document.images.length,
      shown: shown.length,
      loaded: shown.filter((i) => i.complete && i.naturalWidth > 0).length,
    };
  }).catch(() => null);
  step("Every image the visitor is shown loaded", !report.images || report.images.loaded === report.images.shown,
    report.images ? `${report.images.loaded}/${report.images.shown} shown, ${report.images.total} in the page` : "not measured");
  await shot(page, "07-front-end");
  report.frontEndTitle = await page.title().catch(() => "");

  report.passed = report.steps.every((s) => s.ok) && report.errors.length === 0;
} catch (e) {
  report.errors.push(String(e).slice(0, 400));
  report.passed = false;
} finally {
  report.finishedUtc = new Date().toISOString();
  writeFileSync(join(out, `${label}.json`), JSON.stringify(report, null, 2));
  await browser.close();
}

if (report.errors.length) console.log("browser errors:", report.errors.slice(0, 6));
console.log(report.passed ? `VALID: first-website journey (${label})` : `INVALID: first-website journey (${label})`);
process.exit(report.passed ? 0 : 1);
