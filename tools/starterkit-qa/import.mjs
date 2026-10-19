// Logs into the local backoffice and imports a starter kit through the real Management API.
import { createRequire } from "module";
import fs from "fs";
// Usage: QA_USER=… QA_PASSWORD=… node import.mjs <kitId> <siteName> <hostname> <result.json>
// Env: QA_BACKOFFICE (default https://127.0.0.1:5443), PLAYWRIGHT_MODULES (global node_modules path), CHROMIUM (executable).
const require = createRequire(process.env.PLAYWRIGHT_MODULES || import.meta.url);
const { chromium } = require("playwright");
const [kitId, siteName, hostname, out] = process.argv.slice(2);
const BO = process.env.QA_BACKOFFICE || "https://127.0.0.1:5443";
const browser = await chromium.launch(process.env.CHROMIUM ? { executablePath: process.env.CHROMIUM } : {});
const ctx = await browser.newContext({ ignoreHTTPSErrors: true });
const bo = await ctx.newPage();
let token = null;
bo.on("request", (r) => { const a = r.headers()["authorization"]; if (a && a.startsWith("Bearer ")) token = a; });
await bo.goto(BO + "/umbraco", { waitUntil: "networkidle" });
if (await bo.locator("#username-input").isVisible({ timeout: 8000 }).catch(() => false)) {
  await bo.locator("#username-input").fill(process.env.QA_USER);
  await bo.locator("#password-input").fill(process.env.QA_PASSWORD);
  await bo.getByRole("button", { name: /login/i }).click();
}
for (let i = 0; i < 30 && !token; i++) await bo.waitForTimeout(1000);
if (!token) { console.log("NO TOKEN"); process.exit(1); }
const started = Date.now();
// The import can outlast the browser call on big kits; the server finishes it either way.
const res = await bo.evaluate(async ({ token, kitId, siteName, hostname }) => {
  const r = await fetch("/umbraco/management/api/v1/umbfy/starter-kit/starter-sites", {
    method: "POST", headers: { "Content-Type": "application/json", Authorization: token },
    body: JSON.stringify({ kitId, siteName, hostname, createEditorGroup: false }),
  });
  return { status: r.status, body: await r.text() };
}, { token, kitId, siteName, hostname });
fs.writeFileSync(out, res.body);
const j = JSON.parse(res.body || "{}");
console.log("status", res.status, "pages", j.pagesCreated, "media", j.mediaCreated, "warnings", (j.warnings || []).length, "error", j.error, "secs", Math.round((Date.now() - started) / 1000));
await browser.close();
