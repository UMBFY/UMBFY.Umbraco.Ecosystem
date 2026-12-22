// Starter Kit audit screenshots (TEST-3): imports every kit through the Starter Sites dashboard and captures each
// new website's pages, unattended.
//
//   UMBFY_BO_USER=admin@example.com UMBFY_BO_PASSWORD='…' \
//     node scripts/sk-audit-screenshots.mjs --base https://localhost:44317 --site-url "https://{host}:44317" --out artifacts/sk-audit
//
// --base       the backoffice URL.
// --site-url   how a website is reached; {host} is replaced by its hostname. Defaults to --base's scheme and port.
// --suffix     hostname suffix for the new websites (default sk-audit.test). Chromium resolves *.<suffix> to
//              --resolve-to (default 127.0.0.1) with --host-resolver-rules, so no /etc/hosts entry or Host header
//              is needed, and every page loads its CSS, images and scripts from the same hostname.
// --kits       comma-separated kits, matched against the start of the kit name, e.g. "saas,agency" (default: all).
// --pages      pages per website besides the home page, taken from its main menu (default 5).
//
// Imports go through the dashboard's own controls (kit card, Site name, Domain, Create website), the same way an
// editor does it, so the backoffice keeps its own session and no Management API token is needed. Each run uses new
// site names and hostnames, so it can be repeated on the same database.
//
// Writes fe-<kit>-<page>.png (1440 px), fe-<kit>-home-mobile.png (390 px), import-<kit>.png and report.json.
// Exit code 1 when an import fails, a page doesn't answer 200, or two kits produce the same home page.
// PLAYWRIGHT_CHROMIUM_PATH overrides the browser executable.
import { createRequire } from "module";
import { createHash } from "crypto";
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
const base = arg("base", "https://localhost:44317").replace(/\/$/, "");
const baseUrl = new URL(base);
const siteUrl = arg("site-url", `${baseUrl.protocol}//{host}${baseUrl.port ? ":" + baseUrl.port : ""}`).replace(/\/$/, "");
const suffix = arg("suffix", "sk-audit.test");
const resolveTo = arg("resolve-to", "127.0.0.1");
const onlyKits = arg("kits", "").split(",").map((k) => k.trim()).filter(Boolean);
const pagesPerSite = Number(arg("pages", "5"));
const out = arg("out", "artifacts/sk-audit");
const user = process.env.UMBFY_BO_USER;
const password = process.env.UMBFY_BO_PASSWORD;
if (!user || !password) {
  console.error("Set UMBFY_BO_USER and UMBFY_BO_PASSWORD (an administrator).");
  process.exit(2);
}
mkdirSync(out, { recursive: true });

const run = Date.now().toString(36);
const browser = await chromium.launch({
  executablePath: chromiumExecutablePath(),
  args: [`--host-resolver-rules=MAP *.${suffix} ${resolveTo}`],
});
const ctx = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1440, height: 900 } });
const page = await ctx.newPage();
const report = { base, siteUrl, run, imports: [], pages: [], issues: [] };

// Sign in and open the dashboard.
await page.goto(`${base}/umbraco`, { waitUntil: "networkidle" });
await page.locator("#username-input").fill(user);
await page.locator("#password-input").fill(password);
await page.getByRole("button", { name: /login/i }).click();
await page.waitForTimeout(6000);
const dashboard = page.locator("umbfy-starter-sites-dashboard");
const openDashboard = async () => {
  await page.goto(`${base}/umbraco/section/content/dashboard/starter-sites`, { waitUntil: "networkidle" });
  await dashboard.locator("button.kit").first().waitFor({ timeout: 60000 });
};
await openDashboard();

// Kits as the dashboard lists them: the card title is the kit name.
const kitNames = (await dashboard.locator("button.kit .kit__body strong").allInnerTexts()).map((n) => n.trim());
const kits = kitNames.map((name) => ({ name, id: name.toLowerCase().replace(/&/g, "").replace(/[^a-z0-9]+/g, "-").replace(/^-|-$/g, "") }))
  .filter((k) => !onlyKits.length || onlyKits.some((only) => k.id.startsWith(only)));
if (!kits.length) throw new Error("No kits found in the Starter Sites dashboard");

for (const kit of kits) {
  const key = kit.id;
  const host = `${key}-${run}.${suffix}`;
  const siteName = `Audit ${kit.name} ${run}`;
  await openDashboard();
  // Choosing a kit also selects its recommended theme.
  await dashboard.locator("button.kit", { has: page.locator("strong", { hasText: kit.name }) }).first().click();
  await dashboard.locator("#site-name input").fill(siteName);
  await dashboard.locator("#host-name input").fill(new URL(siteUrl.replace("{host}", host)).host);
  await dashboard.locator("uui-button[label='Create website']").click();
  const notice = dashboard.locator(".notice");
  await notice.waitFor({ timeout: 180000 });
  const ok = (await notice.getAttribute("class"))?.includes("notice--success") ?? false;
  const message = (await notice.innerText()).replace(/\s+/g, " ").trim().slice(0, 300);
  await page.screenshot({ path: join(out, `import-${key}.png`) });
  report.imports.push({ kit: kit.id, siteName, host, ok, message });
  console.log(`${ok ? "✓" : "✗"} import ${kit.id} → ${host}`);
  if (!ok) report.issues.push(`Import failed for ${kit.id}: ${message}`);
}

// Front end: home, then the first pages of its main menu, at desktop width; the home again at phone width.
const fe = await ctx.newPage();
const homes = new Map();
const capture = async (kit, url, slug) => {
  const resp = await fe.goto(url, { waitUntil: "networkidle", timeout: 60000 }).catch((e) => ({ error: e }));
  const status = resp?.status?.() ?? 0;
  report.pages.push({ kit, url, status, title: status ? await fe.title() : null });
  if (status !== 200) {
    report.issues.push(`${url}: ${status || resp?.error?.message?.split("\n")[0]}`);
    return false;
  }
  await fe.screenshot({ path: join(out, `fe-${kit}-${slug}.png`), fullPage: true });
  return true;
};
for (const imp of report.imports.filter((i) => i.ok)) {
  const key = imp.kit;
  const origin = siteUrl.replace("{host}", imp.host);
  if (!(await capture(key, `${origin}/`, "home"))) continue;
  const main = (await fe.locator("main").innerHTML().catch(() => "")).replace(new RegExp(run, "g"), "");
  homes.set(imp.kit, createHash("sha256").update(main).digest("hex"));
  const links = await fe.locator("header nav a[href]").evaluateAll((as, origin) =>
    [...new Set(as.map((a) => a.href).filter((h) => h.startsWith(origin) && new URL(h).pathname !== "/"))], origin);
  for (const link of links.slice(0, pagesPerSite)) {
    await capture(key, link, new URL(link).pathname.replace(/^\/|\/$/g, "").replace(/\//g, "__"));
  }
  await fe.setViewportSize({ width: 390, height: 844 });
  await fe.goto(`${origin}/`, { waitUntil: "networkidle" });
  await fe.screenshot({ path: join(out, `fe-${key}-home-mobile.png`), fullPage: true });
  await fe.setViewportSize({ width: 1440, height: 900 });
}
const hashes = [...homes.values()];
if (new Set(hashes).size !== hashes.length) report.issues.push("Two or more kits produced the same home page");

await browser.close();
writeFileSync(join(out, "report.json"), JSON.stringify(report, null, 2));
console.log(`imports: ${report.imports.filter((i) => i.ok).length}/${report.imports.length}, pages: ${report.pages.filter((p) => p.status === 200).length}/${report.pages.length}, distinct homes: ${new Set(hashes).size}/${hashes.length}`);
console.log(report.issues.length ? `issues: ${report.issues.length}\n  ${report.issues.join("\n  ")}` : "issues: 0");
process.exit(report.issues.length ? 1 : 0);
