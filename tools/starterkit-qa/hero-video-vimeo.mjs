// Hero video script (umbfy-hero-video.js) against fake YouTube / Vimeo players that speak the providers' real
// postMessage protocols. Playwright serves them at the providers' origins, so the origin checks are real.
// Usage: PLAYWRIGHT_MODULES=… [CHROMIUM=…] QA_SITE=http://qa.test:5080 node hero-video-vimeo.mjs
// Needs the QA kit pages /qa-hero/hero-mediasource-youtube/ and /qa-hero/hero-mediasource-vimeo/.
import { createRequire } from "module";
const { chromium } = createRequire(process.env.PLAYWRIGHT_MODULES || import.meta.url)("playwright");
const SITE = process.env.QA_SITE || "http://qa.test:5080";
const FAKE = `<!doctype html><html><body style="margin:0;background:#00c"><script>
  window.calls = []; const listen = new Set();
  const post = (m) => parent.postMessage(JSON.stringify(m), "*");
  addEventListener("message", (e) => {
    const d = typeof e.data === "string" ? JSON.parse(e.data) : e.data;
    window.calls.push(d.method + (d.value !== undefined ? ":" + d.value : ""));
    if (d.method === "ping") post({ event: "ready" });
    if (d.method === "addEventListener") listen.add(d.value);
    if (d.method === "play" && listen.has("play")) post({ event: "play" });
    if (d.method === "pause" && listen.has("pause")) post({ event: "pause" });
  });
  post({ event: "ready" });
</script></body></html>`;
const browser = await chromium.launch({ ...(process.env.CHROMIUM ? { executablePath: process.env.CHROMIUM } : {}), args: ["--host-resolver-rules=MAP *.test 127.0.0.1"] });
const ctx = await browser.newContext({ viewport: { width: 1280, height: 900 } });
await ctx.route(/player\.vimeo\.com\/video\//, (r) => r.fulfill({ status: 200, contentType: "text/html", body: FAKE }));
const page = await ctx.newPage();
await page.goto(SITE + "/qa-hero/hero-mediasource-vimeo/", { waitUntil: "domcontentloaded" });
await page.waitForTimeout(3000);
const cls = async () => (await page.locator('[data-umbfy-component="hero"]').getAttribute("class")) ?? "";
const frame = page.frames().find((f) => f.url().includes("player.vimeo"));
const calls = async () => (await frame.evaluate(() => window.calls)).join(",");
const out = [];
out.push(((await cls()).includes("umbfy-hero--video-playing") ? "PASS" : "FAIL") + " [vimeo] revealed once playing — " + (await calls()));
await page.locator("[data-umbfy-hero-pause]").click(); await page.waitForTimeout(600);
out.push((!(await cls()).includes("umbfy-hero--video-playing") ? "PASS" : "FAIL") + " [vimeo] pause hides the player");
await page.locator("[data-umbfy-hero-sound]").click(); await page.waitForTimeout(600);
out.push(((await calls()).includes("setVolume:1") && (await cls()).includes("umbfy-hero--video-playing") ? "PASS" : "FAIL") + " [vimeo] unmute turns sound on and plays — " + (await calls()));
console.log(out.join("\n"));
await browser.close();
