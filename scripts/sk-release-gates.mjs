// Starter Kit V1 release gates: accessibility, SEO and performance measured against a running site.
//
//   npm i axe-core --no-save --prefix <somewhere>            # axe-core is not a repository dependency
//   AXE_CORE_PATH=<somewhere>/node_modules/axe-core/axe.min.js \
//     node scripts/sk-release-gates.mjs --site https://agency-studio-x.sk-audit.test:44372 --out artifacts/sk-gates
//
// --site     the website's own URL (scheme, host and port), as an editor would visit it.
// --pages    how many pages besides the home page to audit, taken from the main menu (default 4).
// --out      directory for report.json and the per-page screenshots (default artifacts/sk-gates).
// --resolve-to  where *.test hostnames resolve (default 127.0.0.1).
//
// Measures, per page: axe-core 2.2 AA violations; the SEO signals a site must carry (title, meta description,
// canonical, html lang, viewport, exactly one h1, image alt text); and the performance figures a page is judged
// on (LCP, CLS, transfer bytes by type, images without intrinsic dimensions, cache headers on static assets).
// Writes report.json and prints a table. Exit code 1 when a critical or serious accessibility violation is found,
// a required SEO signal is missing, or a page does not answer 200 — nothing is skipped to make the run pass.
import { createRequire } from "module";
import { mkdirSync, writeFileSync, readFileSync } from "fs";
import { join } from "path";

const require = createRequire(import.meta.url);
const { chromium } = (() => {
  try { return require("playwright"); } catch { return createRequire("/opt/node22/lib/node_modules/")("playwright"); }
})();

const arg = (name, fallback) => {
  const i = process.argv.indexOf(`--${name}`);
  return i > 0 ? process.argv[i + 1] : fallback;
};
const site = arg("site", "").replace(/\/$/, "");
if (!site) {
  console.error("Set --site to the website's URL, e.g. --site https://agency-studio-x.sk-audit.test:44372");
  process.exit(2);
}
const siteHost = new URL(site).hostname;
const pagesToAudit = Number(arg("pages", "4"));
const resolveTo = arg("resolve-to", "127.0.0.1");
const out = arg("out", "artifacts/sk-gates");
const axePath = process.env.AXE_CORE_PATH || require.resolve("axe-core/axe.min.js");
const axeSource = readFileSync(axePath, "utf8");
mkdirSync(out, { recursive: true });

const browser = await chromium.launch({
  executablePath: process.env.PLAYWRIGHT_CHROMIUM_PATH || undefined,
  // direct:// keeps the audit off any outbound proxy: every request must reach this host.
  args: [`--host-resolver-rules=MAP ${siteHost} ${resolveTo}`, "--proxy-server=direct://", "--proxy-bypass-list=<-loopback>"],
});
const ctx = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1440, height: 900 } });
const report = { site, measuredAt: new Date().toISOString(), pages: [], siteFiles: {}, failures: [] };
const fail = (what) => { report.failures.push(what); console.error(`  ✗ ${what}`); };

const page = await ctx.newPage();

// Collect every response so transfer sizes and cache headers are measured, not estimated.
let transfer = [];
page.on("response", async (res) => {
  const headers = res.headers();
  transfer.push({
    url: res.url(),
    status: res.status(),
    type: (headers["content-type"] || "").split(";")[0],
    bytes: Number(headers["content-length"] || 0),
    cacheControl: headers["cache-control"] || "",
  });
});

const audit = async (url, name) => {
  transfer = [];
  const response = await page.goto(url, { waitUntil: "load", timeout: 60000 });
  const status = response ? response.status() : 0;
  if (status !== 200) fail(`${name} answered ${status}`);
  await page.waitForTimeout(2500);
  // Settle layout shifts that only happen once the page is scrolled.
  await page.evaluate(() => window.scrollTo(0, document.body.scrollHeight));
  await page.waitForTimeout(1500);
  await page.evaluate(() => window.scrollTo(0, 0));
  await page.waitForTimeout(500);

  const seo = await page.evaluate(() => {
    const meta = (sel) => document.querySelector(sel)?.getAttribute("content") || null;
    const images = [...document.images];
    return {
      title: document.title || null,
      description: meta('meta[name="description"]'),
      viewport: meta('meta[name="viewport"]'),
      robots: meta('meta[name="robots"]'),
      canonical: document.querySelector('link[rel="canonical"]')?.getAttribute("href") || null,
      lang: document.documentElement.getAttribute("lang"),
      h1Count: document.querySelectorAll("h1").length,
      headingOrderGaps: (() => {
        const levels = [...document.querySelectorAll("h1,h2,h3,h4,h5,h6")].map((h) => Number(h.tagName[1]));
        let gaps = 0;
        for (let i = 1; i < levels.length; i++) if (levels[i] - levels[i - 1] > 1) gaps++;
        return gaps;
      })(),
      images: images.length,
      imagesWithoutAlt: images.filter((i) => !i.hasAttribute("alt")).length,
      imagesWithoutDimensions: images.filter((i) => !(i.getAttribute("width") && i.getAttribute("height"))).length,
      imagesLazy: images.filter((i) => i.getAttribute("loading") === "lazy").length,
      links: document.querySelectorAll("a[href]").length,
    };
  });

  const vitals = await page.evaluate(() => new Promise((resolve) => {
    let lcp = 0;
    let cls = 0;
    try {
      new PerformanceObserver((list) => { for (const e of list.getEntries()) lcp = Math.max(lcp, e.startTime); })
        .observe({ type: "largest-contentful-paint", buffered: true });
      new PerformanceObserver((list) => { for (const e of list.getEntries()) if (!e.hadRecentInput) cls += e.value; })
        .observe({ type: "layout-shift", buffered: true });
    } catch { /* an older engine: the figures stay 0 and are reported as such */ }
    setTimeout(() => {
      const nav = performance.getEntriesByType("navigation")[0];
      resolve({
        lcpMs: Math.round(lcp),
        cls: Number(cls.toFixed(4)),
        domContentLoadedMs: nav ? Math.round(nav.domContentLoadedEventEnd) : null,
        loadMs: nav ? Math.round(nav.loadEventEnd) : null,
        ttfbMs: nav ? Math.round(nav.responseStart) : null,
      });
    }, 1200);
  }));

  await page.addScriptTag({ content: axeSource });
  const axe = await page.evaluate(async () => {
    const results = await window.axe.run(document, { runOnly: { type: "tag", values: ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"] } });
    return {
      violations: results.violations.map((v) => ({
        id: v.id,
        impact: v.impact,
        help: v.help,
        nodes: v.nodes.length,
        // The first few offending elements, so a violation can be found in the markup without re-running the audit.
        targets: v.nodes.slice(0, 5).map((n) => ({ target: n.target.join(" "), summary: (n.failureSummary || "").replace(/\s+/g, " ").slice(0, 240) })),
      })),
      passes: results.passes.length,
      incomplete: results.incomplete.map((v) => v.id),
    };
  });

  const byType = {};
  let bytes = 0;
  let withoutContentLength = 0;
  const uncached = [];
  for (const r of transfer) {
    const group = r.type.startsWith("image/") ? "image"
      : r.type.includes("javascript") ? "script"
      : r.type.includes("css") ? "style"
      : r.type.includes("font") ? "font"
      : r.type.includes("html") ? "document" : "other";
    if (!r.bytes) withoutContentLength++;
    byType[group] = (byType[group] || 0) + r.bytes;
    bytes += r.bytes;
    if (group !== "document" && r.status === 200 && !/max-age|immutable/.test(r.cacheControl)) uncached.push(r.url);
  }

  const serious = axe.violations.filter((v) => v.impact === "critical" || v.impact === "serious");
  if (serious.length) fail(`${name}: ${serious.length} serious/critical accessibility violation(s): ${serious.map((v) => v.id).join(", ")}`);
  for (const [field, value] of Object.entries({ title: seo.title, description: seo.description, canonical: seo.canonical, lang: seo.lang, viewport: seo.viewport })) {
    if (!value) fail(`${name}: no ${field}`);
  }
  if (seo.h1Count !== 1) fail(`${name}: ${seo.h1Count} h1 elements (expected 1)`);
  if (seo.imagesWithoutAlt) fail(`${name}: ${seo.imagesWithoutAlt} image(s) without an alt attribute`);

  await page.screenshot({ path: join(out, `gate-${name}.png`), fullPage: false });
  const record = {
    name, url, status, seo, vitals,
    transfer: { requests: transfer.length, bytes, byType, uncachedStaticAssets: uncached.length, withoutContentLength },
    axe: { violations: axe.violations.length, serious: serious.length, passedChecks: axe.passes, incomplete: axe.incomplete, detail: axe.violations },
  };
  report.pages.push(record);
  console.log(`  ${name}: ${status} · LCP ${vitals.lcpMs}ms · CLS ${vitals.cls} · ${(bytes / 1024).toFixed(0)} kB in ${transfer.length} requests · axe ${axe.violations.length} violation(s), ${axe.passes} check(s) passed`);
  return record;
};

console.log(`Auditing ${site}`);

// robots.txt and sitemap.xml, once for the site. Fetched through the page so the browser's own host resolution applies.
for (const file of ["robots.txt", "sitemap.xml"]) {
  const res = await page.goto(`${site}/${file}`, { waitUntil: "load", timeout: 60000 });
  const status = res ? res.status() : 0;
  const body = status === 200 ? await page.content() : "";
  report.siteFiles[file] = { status, bytes: body.length };
  if (status !== 200) fail(`${file} answered ${status}`);
}

await audit(site + "/", "home");

// Follow the main menu for the rest, in the order an editor put them there.
const links = await page.evaluate((origin) => {
  const nav = document.querySelector("nav, header nav, .umbfy-nav") || document;
  return [...nav.querySelectorAll("a[href]")]
    .map((a) => a.href)
    .filter((h) => h.startsWith(origin) && !h.includes("#") && h !== origin + "/");
}, site);
for (const href of [...new Set(links)].slice(0, pagesToAudit)) {
  const name = new URL(href).pathname.replace(/\//g, "-").replace(/^-|-$/g, "") || "page";
  await audit(href, name);
}

writeFileSync(join(out, "report.json"), JSON.stringify(report, null, 2));
await browser.close();
console.log(`\n${report.pages.length} page(s) audited, ${report.failures.length} failure(s). Report: ${join(out, "report.json")}`);
process.exit(report.failures.length ? 1 : 0);
