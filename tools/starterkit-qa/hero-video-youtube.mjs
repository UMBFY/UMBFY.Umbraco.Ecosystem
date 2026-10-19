// Hero video script (umbfy-hero-video.js) against fake YouTube / Vimeo players that speak the providers' real
// postMessage protocols. Playwright serves them at the providers' origins, so the origin checks are real.
// Usage: PLAYWRIGHT_MODULES=… [CHROMIUM=…] QA_SITE=http://qa.test:5080 node hero-video-youtube.mjs
// Needs the QA kit pages /qa-hero/hero-mediasource-youtube/ and /qa-hero/hero-mediasource-vimeo/.
import { createRequire } from "module";
const { chromium } = createRequire(process.env.PLAYWRIGHT_MODULES || import.meta.url)("playwright");
const SITE = process.env.QA_SITE || "http://qa.test:5080";
const FAKE = `<!doctype html><html><body style="margin:0;background:#c00"><script>
  window.commands = [];
  let state = -1;
  const post = (m) => parent.postMessage(JSON.stringify(m), "*");
  addEventListener("message", (e) => {
    const d = JSON.parse(e.data);
    if (d.event === "listening") { post({ event: "onReady" }); }
    if (d.event === "command") {
      window.commands.push(d.func);
      if (d.func === "playVideo") { state = 1; post({ event: "onStateChange", info: 1 }); }
      if (d.func === "pauseVideo") { state = 2; post({ event: "onStateChange", info: 2 }); }
    }
  });
</script></body></html>`;
const browser = await chromium.launch({ ...(process.env.CHROMIUM ? { executablePath: process.env.CHROMIUM } : {}), args: ["--host-resolver-rules=MAP *.test 127.0.0.1"] });
const results = [];
const check = (name, ok, detail = "") => { results.push(`${ok ? "PASS" : "FAIL"} ${name}${detail ? " — " + detail : ""}`); };
for (const reduced of [false, true]) {
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 900 }, reducedMotion: reduced ? "reduce" : "no-preference" });
  await ctx.route(/youtube-nocookie\.com\/embed\//, (route) => route.fulfill({ status: 200, contentType: "text/html", body: FAKE }));
  const page = await ctx.newPage();
  await page.goto(SITE + "/qa-hero/hero-mediasource-youtube/", { waitUntil: "domcontentloaded" });
  await page.waitForTimeout(3000);
  const hero = page.locator('[data-umbfy-component="hero"]');
  const cls = async () => (await hero.getAttribute("class")) ?? "";
  const opacity = () => page.locator("iframe[data-umbfy-hero-player]").evaluate((f) => getComputedStyle(f).opacity);
  const frame = page.frames().find((f) => f.url().includes("youtube-nocookie"));
  const commands = async () => frame ? frame.evaluate(() => window.commands) : [];
  const tag = reduced ? "[reduced motion]" : "[normal]";
  check(`${tag} hero is waiting for the player`, (await cls()).includes("umbfy-hero--video-waiting"));
  if (!reduced) {
    check(`${tag} player revealed once playing`, (await cls()).includes("umbfy-hero--video-playing"), await cls());
    await page.waitForTimeout(600);
    check(`${tag} iframe visible`, (await opacity()) === "1", "opacity " + (await opacity()));
    await page.locator("[data-umbfy-hero-pause]").click();
    await page.waitForTimeout(700);
    check(`${tag} pause sends pauseVideo and hides the player`, (await commands()).includes("pauseVideo") && !(await cls()).includes("umbfy-hero--video-playing"), (await commands()).join(","));
    check(`${tag} pause button reads Play video`, (await page.locator("[data-umbfy-hero-pause]").getAttribute("aria-label")) === "Play video");
    await page.locator("[data-umbfy-hero-pause]").click();
    await page.waitForTimeout(700);
    check(`${tag} play again reveals`, (await cls()).includes("umbfy-hero--video-playing"));
    await page.locator("[data-umbfy-hero-sound]").click();
    await page.waitForTimeout(300);
    check(`${tag} unmute sends unMute`, (await commands()).includes("unMute") && (await page.locator("[data-umbfy-hero-sound]").getAttribute("aria-pressed")) === "true");
  } else {
    await page.waitForTimeout(800);
    check(`${tag} player stays hidden (poster)`, !(await cls()).includes("umbfy-hero--video-playing") && (await opacity()) === "0", (await commands()).join(","));
    check(`${tag} pause button offers Play`, (await page.locator("[data-umbfy-hero-pause]").getAttribute("aria-label")) === "Play video");
    await page.locator("[data-umbfy-hero-pause]").click();
    await page.waitForTimeout(700);
    check(`${tag} visitor can still press play`, (await cls()).includes("umbfy-hero--video-playing"));
  }
  await ctx.close();
}
// No JavaScript: the player shows as before.
const noJs = await browser.newContext({ javaScriptEnabled: false });
await noJs.route(/youtube-nocookie\.com\/embed\//, (route) => route.fulfill({ status: 200, contentType: "text/html", body: FAKE }));
const p2 = await noJs.newPage();
await p2.goto(SITE + "/qa-hero/hero-mediasource-youtube/", { waitUntil: "domcontentloaded" });
check("[no JS] player visible", (await p2.locator("iframe[data-umbfy-hero-player]").evaluate((f) => getComputedStyle(f).opacity)) === "1");
await browser.close();
console.log(results.join("\n"));
