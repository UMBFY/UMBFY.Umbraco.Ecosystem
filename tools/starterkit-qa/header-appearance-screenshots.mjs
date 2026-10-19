#!/usr/bin/env node
/**
 * Validates every Header Design appearance / layout / scroll variation one by one.
 * Screenshots at scroll y = 0, 100, 500. Writes PNGs + results.json.
 */
import { createServer } from "node:http";
import { readFile, mkdir, writeFile } from "node:fs/promises";
import { dirname, join, extname } from "node:path";
import { fileURLToPath } from "node:url";
import net from "node:net";

const root = join(dirname(fileURLToPath(import.meta.url)), "../..");
const outDir = process.env.OUT_DIR || "/opt/cursor/artifacts/header-appearance-all";
const fixture = join(dirname(fileURLToPath(import.meta.url)), "header-appearance-fixture.html");
const offsets = [0, 100, 500];

const LAYOUTS = ["standard", "floating", "minimal", "overlay"];
const APPEARANCES = ["transparent", "solid", "gradient", "glass", "dark-glass", "brand", "dark"];
const SCROLLS = ["none", "solid", "elevate", "change"];
const SCROLLED_APPEARANCES = ["transparent", "solid", "gradient", "glass", "dark-glass", "brand", "dark"];

/** Build the full one-by-one matrix (focused, not cartesian explosion). */
function buildCases() {
  const cases = [];
  const add = (c) => cases.push({ sticky: true, hide: false, content: "hero", scrolled: null, ...c });

  // 1) Every appearance × floating + standard, keep appearance (scroll-none), over hero
  for (const layout of ["floating", "standard"]) {
    for (const appearance of APPEARANCES) {
      add({
        name: `${layout}__${appearance}__scroll-none`,
        layout, appearance, scroll: "none",
      });
    }
  }

  // 2) Every scroll behaviour × floating × transparent (the regression focus)
  for (const scroll of SCROLLS) {
    add({
      name: `floating__transparent__scroll-${scroll}${scroll === "change" || scroll === "solid" ? "__to-solid" : ""}`,
      layout: "floating", appearance: "transparent", scroll,
      scrolled: scroll === "change" || scroll === "solid" ? "solid" : null,
    });
  }

  // 3) Every scroll behaviour × floating × glass
  for (const scroll of SCROLLS) {
    add({
      name: `floating__glass__scroll-${scroll}${scroll === "change" || scroll === "solid" ? "__to-solid" : ""}`,
      layout: "floating", appearance: "glass", scroll,
      scrolled: scroll === "change" || scroll === "solid" ? "solid" : null,
    });
  }

  // 4) Change appearance: glass → each scrolled appearance (floating)
  for (const scrolled of SCROLLED_APPEARANCES) {
    add({
      name: `floating__glass__scroll-change__to-${scrolled}`,
      layout: "floating", appearance: "glass", scroll: "change", scrolled,
    });
  }

  // 5) Remaining layouts (minimal, overlay) × key appearances
  for (const layout of ["minimal", "overlay"]) {
    for (const appearance of ["transparent", "solid", "glass", "dark-glass"]) {
      add({
        name: `${layout}__${appearance}__scroll-${layout === "overlay" ? "solid" : "none"}`,
        layout, appearance,
        scroll: layout === "overlay" ? "solid" : "none",
        scrolled: layout === "overlay" ? "solid" : null,
      });
    }
  }

  // 6) Elevate + hide (floating solid)
  add({ name: "floating__solid__scroll-elevate", layout: "floating", appearance: "solid", scroll: "elevate" });
  add({ name: "floating__solid__scroll-none__hide", layout: "floating", appearance: "solid", scroll: "none", hide: true });

  // 7) Sticky off
  add({ name: "floating__glass__scroll-none__static", layout: "floating", appearance: "glass", scroll: "none", sticky: false });

  // 8) Ordinary page content (no hero) — solid / glass floating
  add({ name: "floating__solid__scroll-none__page", layout: "floating", appearance: "solid", scroll: "none", content: "page" });
  add({ name: "standard__solid__scroll-none__page", layout: "standard", appearance: "solid", scroll: "none", content: "page" });

  // 9) Light hero (readable text check) × transparent floating
  add({ name: "floating__transparent__scroll-none__hero-light", layout: "floating", appearance: "transparent", scroll: "none", hero: "light" });

  // 10) Legacy translucent alias
  add({ name: "floating__translucent__scroll-none", layout: "floating", appearance: "translucent", scroll: "none" });

  return cases;
}

const mime = { ".html": "text/html", ".css": "text/css", ".js": "text/javascript" };

async function freePort() {
  return await new Promise((resolve, reject) => {
    const s = net.createServer();
    s.listen(0, "127.0.0.1", () => {
      const { port } = s.address();
      s.close(() => resolve(port));
    });
    s.on("error", reject);
  });
}

function serve(port) {
  return createServer(async (req, res) => {
    try {
      const url = new URL(req.url, `http://127.0.0.1:${port}`);
      let path = join(root, url.pathname.replace(/^\//, ""));
      if (url.pathname.includes("header-appearance-fixture") || url.pathname === "/") path = fixture;
      const data = await readFile(path);
      res.writeHead(200, { "Content-Type": mime[extname(path)] || "application/octet-stream" });
      res.end(data);
    } catch {
      res.writeHead(404);
      res.end("not found");
    }
  });
}

function caseUrl(port, c) {
  const q = new URLSearchParams({
    layout: c.layout,
    appearance: c.appearance,
    scroll: c.scroll,
    sticky: c.sticky ? "1" : "0",
    content: c.content || "hero",
    name: c.name,
  });
  if (c.scrolled) q.set("scrolled", c.scrolled);
  if (c.hide) q.set("hide", "1");
  if (c.hero) q.set("hero", c.hero);
  return `http://127.0.0.1:${port}/tools/starterkit-qa/header-appearance-fixture.html?${q}`;
}

function isClear(bg) {
  return !bg || bg === "transparent" || bg === "rgba(0, 0, 0, 0)" || bg === "rgba(0,0,0,0)";
}

async function main() {
  await mkdir(outDir, { recursive: true });
  const cases = buildCases();
  const httpPort = await freePort();
  const server = serve(httpPort);
  await new Promise((r) => server.listen(httpPort, "127.0.0.1", r));

  const puppeteer = await import("puppeteer-core");
  const browser = await puppeteer.default.launch({
    executablePath: "/opt/google/chrome/chrome",
    headless: true,
    args: ["--no-sandbox", "--disable-dev-shm-usage", "--use-gl=angle", "--use-angle=swiftshader-webgl"],
  });

  const results = [];
  const failures = [];
  const page = await browser.newPage();
  await page.setViewport({ width: 1280, height: 800, deviceScaleFactor: 1 });

  for (let i = 0; i < cases.length; i++) {
    const c = cases[i];
    await page.goto(caseUrl(httpPort, c), { waitUntil: "networkidle0", timeout: 60000 });
    for (const y of offsets) {
      await page.evaluate((scrollY) => window.scrollTo(0, scrollY), y);
      await new Promise((r) => setTimeout(r, 160));
      if (c.hide && y > 0) await new Promise((r) => setTimeout(r, 200));
      const file = join(outDir, `${c.name}-y${y}.png`);
      await page.screenshot({ path: file, fullPage: false });
      const measured = await page.evaluate(() => {
        const header = document.getElementById("header");
        const inner = document.querySelector(".umbfy-header__inner");
        const hs = getComputedStyle(header);
        const is = getComputedStyle(inner);
        return {
          classes: header.className,
          outerBg: hs.backgroundColor,
          outerImage: hs.backgroundImage,
          innerBg: is.backgroundColor,
          innerImage: is.backgroundImage,
          scrolled: header.classList.contains("umbfy-header--scrolled"),
          stuck: header.classList.contains("umbfy-header--stuck"),
          hidden: header.classList.contains("umbfy-header--hidden"),
        };
      });
      const row = { ...c, y, file, ...measured };
      results.push(row);

      const innerPainted = !isClear(measured.innerBg) || (measured.innerImage && measured.innerImage !== "none");
      if (c.layout === "floating") {
        if (!isClear(measured.outerBg) && !(measured.outerImage && measured.outerImage !== "none" && isClear(measured.outerBg))) {
          // Floating outer must stay clear (gradients on outer would also be wrong).
          if (!isClear(measured.outerBg)) {
            failures.push(`${c.name}@${y}: floating outer must stay clear, got ${measured.outerBg}`);
          }
        }
      }
      if (c.layout === "floating" && c.appearance === "transparent" && c.scroll === "none") {
        if (innerPainted) {
          failures.push(`${c.name}@${y}: transparent+scroll-none inner must stay clear, got ${measured.innerBg}`);
        }
      }
      if (c.layout === "floating" && c.appearance === "solid" && c.scroll === "none" && !c.hide) {
        if (!innerPainted) {
          failures.push(`${c.name}@${y}: solid+scroll-none inner must stay solid, got ${measured.innerBg}`);
        }
      }
      if (c.scroll === "change" && c.scrolled === "solid" && y >= 100 && c.layout === "floating") {
        if (!innerPainted) {
          failures.push(`${c.name}@${y}: change→solid should paint inner, got ${measured.innerBg}`);
        }
      }

      console.log(`[${i + 1}/${cases.length}] ${c.name} @${y}px → outer=${measured.outerBg} inner=${measured.innerBg} scrolled=${measured.scrolled}`);
    }
  }
  await page.close();

  await browser.close();
  server.close();

  await writeFile(join(outDir, "results.json"), JSON.stringify({ cases: cases.length, shots: results.length, results, failures }, null, 2));

  if (failures.length) {
    console.error(`\n${failures.length} assertion failure(s):`);
    for (const f of failures) console.error(" -", f);
    process.exit(1);
  }
  console.log(`\nOK: ${cases.length} cases × ${offsets.length} offsets = ${results.length} screenshots → ${outDir}`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
