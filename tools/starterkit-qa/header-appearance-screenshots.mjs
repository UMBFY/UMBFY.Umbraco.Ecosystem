#!/usr/bin/env node
/**
 * Captures Floating / Glass header screenshots at top, 100px and 500px scroll.
 * Uses Chrome headless via puppeteer-core (system Google Chrome).
 */
import { createServer } from "node:http";
import { readFile } from "node:fs/promises";
import { createWriteStream } from "node:fs";
import { dirname, join, extname } from "node:path";
import { fileURLToPath } from "node:url";
import { spawn } from "node:child_process";
import net from "node:net";

const root = join(dirname(fileURLToPath(import.meta.url)), "../..");
const outDir = process.env.OUT_DIR || "/opt/cursor/artifacts/header-appearance";
const fixture = join(dirname(fileURLToPath(import.meta.url)), "header-appearance-fixture.html");

const cases = [
  "floating-transparent-none",
  "floating-glass-change-solid",
  "floating-solid",
  "floating-dark-glass",
  "standard-transparent-solid",
];
const offsets = [0, 100, 500];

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
      let path = url.pathname === "/" ? fixture : join(root, url.pathname.replace(/^\//, ""));
      if (url.pathname.includes("header-appearance-fixture")) path = fixture;
      const data = await readFile(path);
      res.writeHead(200, { "Content-Type": mime[extname(path)] || "application/octet-stream" });
      res.end(data);
    } catch {
      res.writeHead(404);
      res.end("not found");
    }
  });
}

async function cdp(port, method, params = {}) {
  const list = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
  const page = list.find((t) => t.type === "page") || list[0];
  const wsUrl = page.webSocketDebuggerUrl;
  const { default: WebSocket } = await import("ws");
  const ws = new WebSocket(wsUrl);
  await new Promise((r, j) => { ws.once("open", r); ws.once("error", j); });
  let id = 0;
  const send = (method, params) => new Promise((resolve, reject) => {
    const mid = ++id;
    const onMsg = (raw) => {
      const msg = JSON.parse(raw.toString());
      if (msg.id === mid) {
        ws.off("message", onMsg);
        if (msg.error) reject(new Error(JSON.stringify(msg.error)));
        else resolve(msg.result);
      }
    };
    ws.on("message", onMsg);
    ws.send(JSON.stringify({ id: mid, method, params }));
  });
  const result = await send(method, params);
  ws.close();
  return result;
}

async function withChrome(debugPort, fn) {
  const chrome = spawn("google-chrome", [
    "--headless=new",
    "--disable-gpu",
    "--no-sandbox",
    "--disable-dev-shm-usage",
    `--remote-debugging-port=${debugPort}`,
    "about:blank",
  ], { stdio: ["ignore", "ignore", "ignore"] });
  for (let i = 0; i < 40; i++) {
    try {
      await fetch(`http://127.0.0.1:${debugPort}/json/version`);
      break;
    } catch {
      await new Promise((r) => setTimeout(r, 150));
    }
  }
  try {
    return await fn();
  } finally {
    chrome.kill("SIGKILL");
  }
}

async function main() {
  await import("fs").then((fs) => fs.promises.mkdir(outDir, { recursive: true }));
  const httpPort = await freePort();
  const debugPort = await freePort();
  const server = serve(httpPort);
  await new Promise((r) => server.listen(httpPort, "127.0.0.1", r));

  // Prefer puppeteer-core if available; else CDP via ws.
  let puppeteer;
  try {
    puppeteer = await import("puppeteer-core");
  } catch {
    const { execSync } = await import("node:child_process");
    execSync("npm install --no-save puppeteer-core ws", { cwd: dirname(fileURLToPath(import.meta.url)), stdio: "inherit" });
    puppeteer = await import(join(dirname(fileURLToPath(import.meta.url)), "node_modules/puppeteer-core/lib/esm/puppeteer/puppeteer-core.js")).catch(() => import("puppeteer-core"));
  }

  const browser = await puppeteer.default.launch({
    executablePath: "/opt/google/chrome/chrome",
    headless: true,
    args: ["--no-sandbox", "--disable-dev-shm-usage", "--use-gl=angle", "--use-angle=swiftshader-webgl"],
  });

  const results = [];
  for (const name of cases) {
    const page = await browser.newPage();
    await page.setViewport({ width: 1280, height: 800, deviceScaleFactor: 1 });
    await page.goto(`http://127.0.0.1:${httpPort}/tools/starterkit-qa/header-appearance-fixture.html?case=${name}`, { waitUntil: "networkidle0" });
    for (const y of offsets) {
      await page.evaluate((scrollY) => window.scrollTo(0, scrollY), y);
      await page.waitForTimeout?.(120);
      await new Promise((r) => setTimeout(r, 150));
      const file = join(outDir, `${name}-y${y}.png`);
      await page.screenshot({ path: file, fullPage: false });
      const classes = await page.evaluate(() => document.getElementById("header").className);
      const outerBg = await page.evaluate(() => getComputedStyle(document.getElementById("header")).backgroundColor);
      const innerBg = await page.evaluate(() => getComputedStyle(document.querySelector(".umbfy-header__inner")).backgroundColor);
      results.push({ name, y, file, classes, outerBg, innerBg });
      console.log(`${name} @${y}px → outer=${outerBg} inner=${innerBg}`);
    }
    await page.close();
  }

  await browser.close();
  server.close();

  // Regression assertions: floating + scroll-none must keep outer transparent at 500px.
  const bad = results.filter((r) =>
    r.name === "floating-transparent-none" && r.y === 500
    && r.outerBg !== "rgba(0, 0, 0, 0)" && r.outerBg !== "transparent");
  if (bad.length) {
    console.error("FAIL: floating transparent scroll-none painted outer background", bad);
    process.exit(1);
  }
  console.log(`Wrote ${results.length} screenshots to ${outDir}`);
}

main().catch((err) => {
  console.error(err);
  process.exit(1);
});
