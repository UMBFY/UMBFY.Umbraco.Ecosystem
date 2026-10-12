// Starter Kit backoffice gallery (TEST-1 / TEST-2): opens every UMBFY editor in the real backoffice on an
// imported Starter Site and records that it rendered, with one screenshot per editor family.
//
//   node scripts/sk-backoffice-gallery.mjs --base https://localhost:44317 --site "Northwind Studio" --out artifacts/sk-gallery
//   Credentials: UMBFY_BO_USER / UMBFY_BO_PASSWORD (an administrator). Requires Playwright (npm i -D playwright or global).
//   PLAYWRIGHT_CHROMIUM_PATH overrides the browser executable.
//
// It discovers the site's Home, Site Settings, Theme, Header, Footer and Menu nodes through the Management API,
// opens each workspace, clicks through every tab, opens the first blocks of the Home page (content, settings and
// "Design & Motion" tabs) and of the menu, and checks which umbfy-sk-* editors rendered.
// Exit code 1 when an editor family is missing or the browser logged an error.
import { createRequire } from "module";
import { mkdirSync, writeFileSync } from "fs";
import { join } from "path";

const require = createRequire(import.meta.url);
const { chromium } = (() => {
  try { return require("playwright"); } catch { return createRequire("/opt/node22/lib/node_modules/")("playwright"); }
})();

const arg = (name, fallback) => {
  const i = process.argv.indexOf(`--${name}`);
  return i > 0 ? process.argv[i + 1] : fallback;
};
const base = arg("base", "https://localhost:44317").replace(/\/$/, "");
const siteName = arg("site", "");
const out = arg("out", "artifacts/sk-gallery");
const user = process.env.UMBFY_BO_USER;
const password = process.env.UMBFY_BO_PASSWORD;
if (!user || !password) {
  console.error("Set UMBFY_BO_USER and UMBFY_BO_PASSWORD (an administrator).");
  process.exit(2);
}
mkdirSync(out, { recursive: true });

/** Every editor the package registers, with where an imported kit shows it. */
const expected = {
  "umbfy-sk-theme-designer": "Theme node",
  "umbfy-sk-header-designer": "Header node / Site Settings › Header & Menu",
  "umbfy-sk-menu-designer": "Menu node",
  "umbfy-sk-footer-designer": "Footer node / Site Settings › Footer",
  "umbfy-sk-layout-preview": "Site Settings › Header & Menu / Footer (above the Custom Layout)",
  "umbfy-sk-component-designer": "Block › Design & Motion",
  "umbfy-sk-variant-picker": "Block settings › Style",
  "umbfy-sk-background-editor": "Block settings › Background",
  "umbfy-sk-spacing-picker": "Block settings › Spacing",
  "umbfy-sk-layout-picker": "Block settings › Layout",
  "umbfy-sk-typography-picker": "Text block settings › Text Style",
  "umbfy-sk-responsive-editor": "Block settings › Responsive",
  "umbfy-sk-color-token-picker": "Block settings › Text Color",
  "umbfy-sk-button-style-picker": "Button › Style",
  "umbfy-sk-tracking-settings": "Button › Tracking",
  "umbfy-sk-icon-picker": "Feature / menu item › Icon",
  "umbfy-sk-theme-selector": "Site Settings › Design › Fallback Style",
  "umbfy-sk-newsletter-target": "Newsletter block › List",
};

const browser = await chromium.launch({ executablePath: process.env.PLAYWRIGHT_CHROMIUM_PATH || undefined });
const ctx = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1500, height: 1100 } });
const page = await ctx.newPage();
const errors = [];
page.on("pageerror", (e) => errors.push(String(e).slice(0, 200)));
page.on("console", (m) => {
  if (m.type() === "error" && !/favicon|Token request failed|Failed to load resource/.test(m.text())) errors.push(m.text().slice(0, 200));
});
let auth = "";
page.on("request", (r) => {
  const h = r.headers().authorization;
  if (h && /management\/api/.test(r.url())) auth = h;
});

await page.goto(`${base}/umbraco`, { waitUntil: "networkidle" });
await page.locator("#username-input").fill(user);
await page.locator("#password-input").fill(password);
await page.getByRole("button", { name: /login/i }).click();
await page.waitForTimeout(6000);

const api = async (path) => {
  const r = await page.request.get(`${base}/umbraco/management/api/v1/${path}`, { headers: { authorization: auth } });
  if (!r.ok()) throw new Error(`${path}: ${r.status()}`);
  return r.json();
};
const typeAlias = new Map();
const aliasOf = async (id) => {
  if (!typeAlias.has(id)) typeAlias.set(id, (await api(`document-type/${id}`)).alias);
  return typeAlias.get(id);
};
const nameOf = (item) => item.variants?.[0]?.name ?? item.name ?? "";
const children = async (id) => (await api(id ? `tree/document/children?parentId=${id}&skip=0&take=200` : "tree/document/root?skip=0&take=200")).items;

// Discover the site's nodes.
const roots = await children(null);
const home = roots.find((r) => (siteName ? nameOf(r) === siteName : true) && r.documentType);
if (!home) throw new Error(`Site "${siteName}" not found at the root`);
const nodes = [{ role: "Home", id: home.id, name: nameOf(home) }];
const config = roots.find((r) => r.documentType && r !== home && /configuration|settings/i.test(nameOf(r)));
const want = { umbfyTheme: "Theme", umbfyHeader: "Header", umbfyFooter: "Footer", umbfyMenu: "Menu" };
const walk = async (id, depth) => {
  if (depth > 3) return;
  for (const item of await children(id)) {
    const role = want[await aliasOf(item.documentType.id)];
    if (role && !nodes.some((n) => n.role === role)) nodes.push({ role, id: item.id, name: nameOf(item) });
    if (item.hasChildren) await walk(item.id, depth + 1);
  }
};
if (config) {
  // This site's own settings (named like its Home) first, then Global Defaults for anything it doesn't have.
  const settings = [];
  for (const item of await children(config.id)) settings.push({ item, alias: await aliasOf(item.documentType.id) });
  const own = settings.find((s) => s.alias === "umbfySiteConfig" && nameOf(s.item) === nodes[0].name);
  if (own) {
    nodes.push({ role: "Site Settings", id: own.item.id, name: nameOf(own.item) });
    await walk(own.item.id, 0);
  }
  for (const s of settings.filter((s) => s !== own && s.alias !== "umbfySiteConfig")) await walk(s.item.id, 0);
}

const seen = new Map(); // element -> { where, shot }
const record = async (where) => {
  for (const el of Object.keys(expected)) {
    if (seen.has(el)) continue;
    // Any visible, rendered instance (the workspace behind an open modal keeps its own, hidden copies).
    const all = page.locator(el);
    let loc = null;
    for (let i = 0; i < (await all.count()); i++) {
      const candidate = all.nth(i);
      if ((await candidate.isVisible().catch(() => false)) &&
          (await candidate.evaluate((e) => (e.shadowRoot?.childElementCount ?? e.childElementCount) > 0))) { loc = candidate; break; }
    }
    if (!loc) continue;
    const shot = join(out, `${el}.png`);
    await loc.scrollIntoViewIfNeeded().catch(() => {});
    await loc.screenshot({ path: shot }).catch(() => {});
    seen.set(el, { where, shot });
  }
};
// Tabs by role inside the given scope: workspace tabs, a block's Content/Settings views and its property tabs.
// (The backoffice header's section links are uui-tabs too, so the scope is always a workspace editor.)
// A block's Content/Settings view switches are icon tabs with no inner text; they are found by accessible name.
const viewNames = ["Content", "Settings"];
const tabNames = async (scope) => {
  const names = (await scope.getByRole("tab").allInnerTexts()).map((t) => t.trim()).filter(Boolean);
  for (const view of viewNames) if (await scope.getByRole("tab", { name: view, exact: true }).count()) names.push(view);
  return [...new Set(names)];
};
const visitTabs = async (where, scope, onTab) => {
  await record(where);
  const done = new Set();
  for (let round = 0; round < 3; round++) {
    // A view switch (Content → Settings) brings its own tabs, so re-read the list until nothing new appears.
    const names = (await tabNames(scope)).filter((n) => !done.has(n));
    if (!names.length) break;
    for (const name of names) {
      done.add(name);
      await scope.getByRole("tab", { name, exact: true }).last().click().catch(() => {});
      await page.waitForTimeout(1200);
      await record(`${where} › ${name}`);
      if (onTab) await onTab(name);
    }
  }
};
const modalScope = () => page.locator("umb-backoffice-modal-container umb-workspace-editor").last();
const closeModal = async () => {
  const close = modalScope().getByRole("button", { name: "Close", exact: true }).last();
  if (await close.isVisible().catch(() => false)) await close.click();
  else await page.keyboard.press("Escape");
  await page.waitForTimeout(800);
  const discard = page.getByRole("button", { name: /discard/i });
  if (await discard.isVisible().catch(() => false)) await discard.click();
};

const openNestedItem = async (where) => {
  // Feature items, menu links, buttons: Block List entries inside the open block.
  const nested = modalScope().locator("umb-block-list-entry");
  if (!(await nested.count())) return;
  await nested.first().click().catch(() => {});
  await page.waitForTimeout(2500);
  if ((await page.locator("umb-backoffice-modal-container umb-workspace-editor").count()) > 1) {
    await visitTabs(`${where} › item`, modalScope());
    await closeModal();
  }
};

// Pages below Home: visited only while an editor family is still unseen (e.g. Text Style lives on Text Section blocks).
for (const item of (await children(home.id)).slice(0, 12)) nodes.push({ role: "Page", id: item.id, name: nameOf(item) });

for (const node of nodes) {
  if (node.role === "Page" && Object.keys(expected).every((e) => seen.has(e))) break;
  await page.goto(`${base}/umbraco/section/content/workspace/document/edit/${node.id}`, { waitUntil: "networkidle" });
  await page.waitForTimeout(2500);
  const workspace = page.locator("umb-workspace-editor").first();
  await visitTabs(`${node.role} (${node.name})`, workspace);
  if (!["Home", "Page", "Menu"].includes(node.role)) continue;

  // Blocks: Block Grid entries on the Home page, Block List entries (menu items) on the menu.
  await workspace.getByRole("tab", { name: "Content", exact: true }).first().click().catch(() => {});
  await page.waitForTimeout(1000);
  const entries = page.locator("umb-workspace-editor").first().locator("umb-block-grid-entry, umb-block-list-entry");
  const count = Math.min(await entries.count(), node.role === "Menu" ? 2 : 10);
  for (let i = 0; i < count; i++) {
    if (Object.keys(expected).every((e) => seen.has(e))) break;
    await entries.nth(i).click().catch(() => {});
    await page.waitForTimeout(2500);
    if (!(await page.locator("umb-backoffice-modal-container umb-workspace-editor").count())) continue;
    const where = `${node.role} block ${i + 1}`;
    let nestedOpened = false;
    await visitTabs(where, modalScope(), async () => {
      if (!nestedOpened && (await modalScope().locator("umb-block-list-entry").count())) {
        nestedOpened = true;
        await openNestedItem(where);
      }
    });
    await closeModal();
  }
}

await browser.close();
const missing = Object.keys(expected).filter((e) => !seen.has(e));
const report = {
  base,
  site: nodes[0]?.name,
  nodes,
  editors: Object.fromEntries(Object.entries(expected).map(([el, place]) => [el, { expectedOn: place, ...(seen.get(el) ?? { missing: true }) }])),
  missing,
  browserErrors: errors,
};
writeFileSync(join(out, "report.json"), JSON.stringify(report, null, 2));
console.log(`editors rendered: ${seen.size}/${Object.keys(expected).length}`);
for (const [el, s] of seen) console.log(`  ✓ ${el} — ${s.where}`);
for (const el of missing) console.log(`  ✗ ${el} (expected on ${expected[el]})`);
console.log(errors.length ? `browser errors: ${errors.length}\n  ${errors.join("\n  ")}` : "browser errors: 0");
process.exit(missing.length || errors.length ? 1 : 0);
