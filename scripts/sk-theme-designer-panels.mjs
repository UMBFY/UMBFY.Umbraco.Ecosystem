// Theme Designer 2.0 panel gallery — imports one kit, opens the Theme node, and screenshots
// every left-nav section plus breakpoint / background variations.
//
//   UMBFY_BO_USER=… UMBFY_BO_PASSWORD=… node scripts/sk-theme-designer-panels.mjs \
//     --base http://127.0.0.1:45753 --out /opt/cursor/artifacts/td-055-panels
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
const base = arg("base", "http://127.0.0.1:45753").replace(/\/$/, "");
const out = arg("out", "artifacts/td-055-panels");
const kitMatch = arg("kit", "Agency");
const user = process.env.UMBFY_BO_USER;
const password = process.env.UMBFY_BO_PASSWORD;
if (!user || !password) {
  console.error("Set UMBFY_BO_USER and UMBFY_BO_PASSWORD");
  process.exit(2);
}
mkdirSync(out, { recursive: true });

const report = { base, kitMatch, panels: [], issues: [], ok: true };

const browser = await chromium.launch({
  executablePath: chromiumExecutablePath(),
  headless: true,
});
const ctx = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1600, height: 1100 } });
const page = await ctx.newPage();
page.setDefaultTimeout(60000);

const shot = async (name) => {
  const path = join(out, `${name}.png`);
  await page.screenshot({ path, fullPage: false });
  report.panels.push(name);
  console.log(`✓ ${name}`);
};

const designer = () => page.locator("umbfy-sk-theme-designer");

await page.goto(`${base}/umbraco`, { waitUntil: "networkidle" });
await page.locator("#username-input").fill(user);
await page.locator("#password-input").fill(password);
await page.getByRole("button", { name: /login/i }).click();
await page.waitForTimeout(6000);

// Import one kit so a Theme node exists.
await page.goto(`${base}/umbraco/section/content/dashboard/starter-sites`, { waitUntil: "networkidle" });
const dashboard = page.locator("umbfy-starter-sites-dashboard");
await dashboard.locator("button.kit").first().waitFor({ timeout: 90000 });
const kitBtn = dashboard.locator("button.kit", { has: page.locator("strong", { hasText: kitMatch }) }).first();
if (!(await kitBtn.count())) {
  report.issues.push(`Kit matching "${kitMatch}" not found`);
  report.ok = false;
} else {
  const run = Date.now().toString(36);
  const siteName = `TD Validate ${run}`;
  const host = `td-${run}.sk-audit.test`;
  await kitBtn.click();
  await dashboard.locator("#site-name input").fill(siteName);
  await dashboard.locator("#host-name input").fill(host);
  await dashboard.locator("uui-button[label='Create website']").click();
  const notice = dashboard.locator(".notice");
  await notice.waitFor({ timeout: 180000 });
  const ok = (await notice.getAttribute("class"))?.includes("notice--success") ?? false;
  const message = (await notice.innerText()).replace(/\s+/g, " ").trim().slice(0, 300);
  report.import = { siteName, host, ok, message };
  console.log(`${ok ? "✓" : "✗"} import → ${siteName}: ${message}`);
  if (!ok) {
    report.ok = false;
    report.issues.push(message);
  }
}

let auth = "";
page.on("request", (r) => {
  const h = r.headers().authorization;
  if (h && /management\/api/.test(r.url())) auth = h;
});
// Nudge a management call by opening content tree.
await page.goto(`${base}/umbraco/section/content`, { waitUntil: "networkidle" });
await page.waitForTimeout(3000);

const api = async (path) => {
  const r = await page.request.get(`${base}/umbraco/management/api/v1/${path}`, { headers: { authorization: auth } });
  if (!r.ok()) throw new Error(`${path}: ${r.status()}`);
  return r.json();
};

const aliasOf = async (id) => (await api(`document-type/${id}`)).alias;
const nameOf = (item) => item.variants?.[0]?.name ?? item.name ?? "";
const children = async (id) => (await api(id ? `tree/document/children?parentId=${id}&skip=0&take=200` : "tree/document/root?skip=0&take=200")).items;

let themeId = null;
const walk = async (id, depth) => {
  if (themeId || depth > 4) return;
  for (const item of await children(id)) {
    const alias = await aliasOf(item.documentType.id);
    if (alias === "umbfyTheme") {
      themeId = item.id;
      report.themeName = nameOf(item);
      return;
    }
    await walk(item.id, depth + 1);
  }
};
for (const root of await children(null)) await walk(root.id, 0);

if (!themeId) {
  report.ok = false;
  report.issues.push("No umbfyTheme document found");
  writeFileSync(join(out, "report.json"), JSON.stringify(report, null, 2));
  console.error(report);
  await browser.close();
  process.exit(1);
}

console.log(`Theme: ${report.themeName} (${themeId})`);
await page.goto(`${base}/umbraco/section/content/workspace/document/edit/${themeId}`, { waitUntil: "networkidle" });
await designer().waitFor({ timeout: 90000 });
await page.waitForTimeout(2000);
await shot("00-overview-nav");

// Expected SK-NEXT-02 panels (button labels in left nav).
const panels = [
  ["Starting look", "01-start"],
  ["Brand colours", "02-brand-colours"],
  ["Colour schemes", "03-colour-schemes"],
  ["Fonts", "04-fonts"],
  ["Text sizes & spacing", "05-text-sizes"],
  ["Text styles", "06-text-styles"],
  ["Containers & layout", "07-containers-layout"],
  ["Spacing & sizing", "08-spacing"],
  ["Button styles", "09-buttons"],
  ["Borders & shadows", "10-borders-shadows"],
  ["Page & surfaces", "11-backgrounds"],
  ["Breakpoints", "12-breakpoints"],
  ["Animations & transitions", "13-motion"],
];

for (const [label, file] of panels) {
  const nav = designer().locator(".td-nav-item", { hasText: label }).first();
  if (!(await nav.count())) {
    report.issues.push(`Missing nav: ${label}`);
    report.ok = false;
    console.log(`✗ missing ${label}`);
    continue;
  }
  await nav.click();
  await page.waitForTimeout(500);
  await shot(file);
}

// All settings + Developer
const allSettings = designer().locator(".td-mode button", { hasText: "All settings" });
if (await allSettings.count()) {
  await allSettings.click();
  await page.waitForTimeout(400);
  const adv = designer().locator(".td-nav-item", { hasText: "Developer settings" }).first();
  if (await adv.count()) {
    await adv.click();
    await page.waitForTimeout(400);
    await shot("14-advanced");
  }
}

// Breakpoint variations
await designer().locator(".td-nav-item", { hasText: "Breakpoints" }).first().click();
await page.waitForTimeout(400);
for (const [name, file] of [
  ["Default", "12a-bp-default"],
  ["Compact", "12b-bp-compact"],
  ["Standard", "12c-bp-standard"],
  ["Wide", "12d-bp-wide"],
]) {
  const btn = designer().locator(".td-preset", { hasText: name }).first();
  if (await btn.count()) {
    await btn.click();
    await page.waitForTimeout(400);
    await shot(file);
  } else {
    report.issues.push(`Missing breakpoint preset: ${name}`);
  }
}

// Background page tiles
await designer().locator(".td-nav-item", { hasText: "Page & surfaces" }).first().click();
await page.waitForTimeout(400);
for (const [name, file] of [
  ["Warm", "11a-bg-warm"],
  ["Cool", "11b-bg-cool"],
  ["Tinted", "11c-bg-tinted"],
]) {
  const tile = designer().locator(".td-tile", { hasText: name }).first();
  if (await tile.count()) {
    await tile.click();
    await page.waitForTimeout(400);
    await shot(file);
  }
}

// Verify group headings present in nav
const groups = await designer().locator(".td-nav-group h3").allInnerTexts();
report.navGroups = groups.map((g) => g.trim());
const expectedGroups = [
  "Get started",
  "Global colours & palettes",
  "Typography",
  "Containers & layout",
  "Spacing & sizing",
  "Buttons & links",
  "Borders & shadows",
  "Backgrounds & gradients",
  "Responsive breakpoints",
  "Animations & transitions",
];
for (const g of expectedGroups) {
  if (!report.navGroups.includes(g)) {
    report.issues.push(`Missing nav group: ${g}`);
    report.ok = false;
  }
}

writeFileSync(join(out, "report.json"), JSON.stringify(report, null, 2));
console.log(JSON.stringify({ ok: report.ok, panels: report.panels.length, issues: report.issues, groups: report.navGroups }, null, 2));
await browser.close();
process.exit(report.ok && report.issues.length === 0 ? 0 : 1);
