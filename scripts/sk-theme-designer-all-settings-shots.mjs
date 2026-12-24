// Theme Designer 0.65 — Essentials vs All settings screenshots.
//
//   UMBFY_BO_USER=… UMBFY_BO_PASSWORD=… node scripts/sk-theme-designer-all-settings-shots.mjs \
//     --base http://127.0.0.1:40131 --out /opt/cursor/artifacts/td-065-all-settings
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
const base = arg("base", "http://127.0.0.1:40131").replace(/\/$/, "");
const out = arg("out", "/opt/cursor/artifacts/td-065-all-settings");
const kitMatch = arg("kit", "Agency");
const user = process.env.UMBFY_BO_USER || process.env.UMBFY_SK001_ADMIN_EMAIL;
const password = process.env.UMBFY_BO_PASSWORD || process.env.UMBFY_SK001_ADMIN_PASSWORD;
if (!user || !password) {
  console.error("Set UMBFY_BO_USER / UMBFY_BO_PASSWORD (or SK001 admin env)");
  process.exit(2);
}
mkdirSync(out, { recursive: true });

const report = { base, kitMatch, panels: [], navEssentials: [], navAll: [], issues: [], ok: true };

const browser = await chromium.launch({
  executablePath: chromiumExecutablePath(),
  headless: true,
});
const ctx = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1600, height: 1100 } });
const page = await ctx.newPage();
page.setDefaultTimeout(90000);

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
await dashboard.locator("button.kit").first().waitFor({ timeout: 120000 });
const kitBtn = dashboard.locator("button.kit", { has: page.locator("strong", { hasText: kitMatch }) }).first();
if (!(await kitBtn.count())) {
  report.issues.push(`Kit matching "${kitMatch}" not found`);
  report.ok = false;
} else {
  const run = Date.now().toString(36);
  const siteName = `TD AllSettings ${run}`;
  const host = `td-as-${run}.sk-audit.test`;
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
  if (themeId || depth > 5) return;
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
await designer().waitFor({ timeout: 120000 });
await page.waitForTimeout(2500);

// Ensure Essentials mode for first shot
const essentialsBtn = designer().locator(".td-mode button", { hasText: "Essentials" });
if (await essentialsBtn.count()) {
  await essentialsBtn.click();
  await page.waitForTimeout(400);
}
report.navEssentials = (await designer().locator(".td-nav-item").allInnerTexts()).map((t) => t.replace(/\s+/g, " ").trim());
await shot("01-essentials-overview");

// Switch to All settings — this is what looks “removed” when stuck on Essentials
const allBtn = designer().locator(".td-mode button", { hasText: "All settings" });
if (!(await allBtn.count())) {
  report.ok = false;
  report.issues.push("All settings mode button missing");
} else {
  await allBtn.click();
  await page.waitForTimeout(600);
}
report.navAll = (await designer().locator(".td-nav-item").allInnerTexts()).map((t) => t.replace(/\s+/g, " ").trim());
report.navGroups = (await designer().locator(".td-nav-group h3").allInnerTexts()).map((g) => g.trim());
await shot("02-all-settings-nav");

const panels = [
  ["Starting look", "03-start"],
  ["Brand colours", "04-brand-colours"],
  ["Colour schemes", "05-colour-schemes"],
  ["Page feel", "06-page-feel"],
  ["Fonts", "07-fonts"],
  ["Body & headings", "08-body-headings"],
  ["Content Styles", "09-content-styles"],
  ["Button Styles", "10-button-styles"],
  ["Header look", "11-header-look"],
  ["Footer look", "12-footer-look"],
  ["Section Styles", "13-section-styles"],
  ["Corners & buttons", "14-corners-buttons"],
  ["Motion & transitions", "15-motion"],
  ["Size & width", "16-size-width"],
  ["Space", "17-space"],
  ["Breakpoints", "18-breakpoints"],
  ["CSS & developer", "19-css-developer"],
  ["Editor permissions", "20-locks"],
];

for (const [label, file] of panels) {
  const nav = designer().locator(".td-nav-item", { hasText: label }).first();
  if (!(await nav.count())) {
    report.issues.push(`Missing All-settings nav: ${label}`);
    report.ok = false;
    console.log(`✗ missing ${label}`);
    continue;
  }
  await nav.click();
  await page.waitForTimeout(700);
  await shot(file);
}

writeFileSync(join(out, "report.json"), JSON.stringify(report, null, 2));
console.log(JSON.stringify({
  ok: report.ok,
  panels: report.panels.length,
  issues: report.issues,
  essentialsNav: report.navEssentials,
  allNav: report.navAll,
  groups: report.navGroups,
}, null, 2));
await browser.close();
process.exit(report.ok ? 0 : 1);
