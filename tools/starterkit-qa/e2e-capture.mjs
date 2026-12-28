#!/usr/bin/env node
/**
 * E2E screenshot capture for CleanHost component library + portal/admin login flows.
 * Uses Playwright if available, else Chrome CDP via puppeteer-core / raw chrome.
 */
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync, existsSync } from 'node:fs';
import { join } from 'node:path';
import { createRequire } from 'node:module';

const OUT = process.env.E2E_OUT || '/opt/cursor/artifacts/screenshots/sk-e2e-full-validation';
const HOST = process.env.QA_HOST || 'http://127.0.0.1:5080';
const PORTAL = process.env.PORTAL_URL || 'http://127.0.0.1:5175';
const ADMIN = process.env.ADMIN_URL || 'http://127.0.0.1:5195';
const PORTAL_USER = process.env.PORTAL_USER || 'demo@umbfy.local';
const PORTAL_PASS = process.env.PORTAL_PASS || 'DemoPassword12!';
const ADMIN_USER = process.env.ADMIN_USER || 'ops@umbfy.local';
const ADMIN_PASS = process.env.ADMIN_PASS || 'OpsPassword12!';
const BO_USER = process.env.BO_USER || 'admin@local.test';
const BO_PASS = process.env.BO_PASS || 'Sk00_1_Val!dation_P@ss1';

mkdirSync(OUT, { recursive: true });
mkdirSync(join(OUT, 'components'), { recursive: true });
mkdirSync(join(OUT, 'variants'), { recursive: true });
mkdirSync(join(OUT, 'portal'), { recursive: true });
mkdirSync(join(OUT, 'admin'), { recursive: true });
mkdirSync(join(OUT, 'backoffice'), { recursive: true });

const require = createRequire(import.meta.url);
let chromium;
try {
  ({ chromium } = await import('playwright'));
} catch {
  try {
    ({ chromium } = require('playwright'));
  } catch {
    console.error('Installing playwright locally…');
    await new Promise((resolve, reject) => {
      const p = spawn('npm', ['install', '--no-save', 'playwright@1.55.0'], {
        stdio: 'inherit',
        cwd: '/workspace',
      });
      p.on('exit', (c) => (c === 0 ? resolve() : reject(new Error('npm install playwright failed'))));
    });
    ({ chromium } = await import('/workspace/node_modules/playwright/index.mjs'));
  }
}

const browser = await chromium.launch({
  headless: true,
  executablePath: process.env.CHROME_PATH || '/opt/google/chrome/chrome',
  args: ['--no-sandbox', '--disable-dev-shm-usage'],
});

const page = await browser.newPage({ viewport: { width: 1440, height: 900 } });
const report = { capturedAt: new Date().toISOString(), shots: [], errors: [] };

async function shot(name, opts = {}) {
  const path = join(OUT, name);
  await page.screenshot({ path, fullPage: !!opts.fullPage });
  report.shots.push(name);
  console.log('shot', name);
}

async function safe(label, fn) {
  try {
    await fn();
  } catch (e) {
    console.error('FAIL', label, e.message);
    report.errors.push({ label, message: String(e.message || e) });
  }
}

// —— Component library index + full page ——
await safe('library-index', async () => {
  const idx = await (await fetch(`${HOST}/__umbfy/validation/component-library/index`)).json();
  writeFileSync(join(OUT, 'component-library-index.json'), JSON.stringify(idx, null, 2));
  report.componentCount = idx.componentCount;
  report.variantCount = idx.variantCount;
  report.components = idx.components;

  await page.goto(`${HOST}/__umbfy/validation/component-library`, { waitUntil: 'networkidle', timeout: 120000 });
  await shot('fe-component-library-top.png');
  await shot('fe-component-library-full.png', { fullPage: true });
  await page.setViewportSize({ width: 390, height: 844 });
  await shot('fe-component-library-mobile.png', { fullPage: true });
  await page.setViewportSize({ width: 1440, height: 900 });

  for (const c of idx.components) {
    const slug = c.componentId.replace(/^umbfy\.component\./, '').replace(/[^\w.-]+/g, '-');
    await page.goto(`${HOST}${c.pageUrl}`, { waitUntil: 'networkidle', timeout: 90000 });
    await shot(`components/fe-comp-${slug}.png`, { fullPage: true });
    for (const v of c.variants) {
      const key = slug;
      const anchor = `#lib-${key}-${v}`;
      const el = await page.$(anchor);
      if (el) {
        await el.scrollIntoViewIfNeeded();
        await el.screenshot({ path: join(OUT, `variants/fe-var-${slug}--${v}.png`) }).catch(async () => {
          await shot(`variants/fe-var-${slug}--${v}.png`);
        });
        report.shots.push(`variants/fe-var-${slug}--${v}.png`);
      } else {
        report.errors.push({ label: `variant-${slug}-${v}`, message: 'anchor missing' });
      }
    }
  }
});

// —— CleanHost smoke JSON ——
await safe('smoke-json', async () => {
  for (const path of [
    '/__umbfy/validation/runtime',
    '/__umbfy/validation/starter-kit',
    '/__umbfy/validation/marketing-components/smoke',
    '/__umbfy/validation/foundation-components/smoke',
    '/__umbfy/validation/inventory',
  ]) {
    const res = await fetch(`${HOST}${path}`);
    const body = await res.text();
    const name = path.split('/').pop();
    writeFileSync(join(OUT, `smoke-${name}.json`), body);
    report.shots.push(`smoke-${name}.json`);
  }
});

// —— Backoffice login ——
await safe('backoffice', async () => {
  await page.goto(`${HOST}/umbraco`, { waitUntil: 'domcontentloaded', timeout: 90000 });
  await page.waitForTimeout(2000);
  await shot('backoffice/bo-00-login.png');
  const email = page.locator('input[type="email"], input[name="username"], #username, input[type="text"]').first();
  const pass = page.locator('input[type="password"]').first();
  if (await email.count()) {
    await email.fill(BO_USER);
    await pass.fill(BO_PASS);
    await page.locator('button[type="submit"], uui-button').first().click({ force: true }).catch(() => {});
    // Umbraco login button may be shadow DOM
    await page.evaluate(({ u, p }) => {
      const root = document.querySelector('umb-login') || document.body;
      const inputs = root.querySelectorAll?.('input') || document.querySelectorAll('input');
      // fallback fill already done
    }, { u: BO_USER, p: BO_PASS });
    await page.waitForTimeout(4000);
    await shot('backoffice/bo-01-after-login.png');
  }
});

// —— Customer portal ——
await safe('portal', async () => {
  await page.goto(`${PORTAL}/account/login`, { waitUntil: 'networkidle', timeout: 60000 });
  await shot('portal/portal-01-login.png');
  await page.fill('input[type="email"], input[name="Email"], #Email', PORTAL_USER).catch(async () => {
    const inputs = page.locator('input');
    await inputs.nth(0).fill(PORTAL_USER);
  });
  await page.fill('input[type="password"], input[name="Password"], #Password', PORTAL_PASS);
  await page.click('button[type="submit"]');
  await page.waitForTimeout(2500);
  await shot('portal/portal-02-after-login.png');
  for (const path of ['/dashboard', '/licenses', '/packages', '/support', '/account/register']) {
    const slug = path.replace(/\//g, '-').replace(/^-/, '');
    await page.goto(`${PORTAL}${path}`, { waitUntil: 'domcontentloaded', timeout: 30000 }).catch(() => {});
    await page.waitForTimeout(800);
    await shot(`portal/portal-${slug}.png`);
  }
});

// —— Admin portal ——
await safe('admin', async () => {
  await page.goto(`${ADMIN}/account/login`, { waitUntil: 'networkidle', timeout: 60000 });
  await shot('admin/admin-01-login.png');
  await page.fill('input[type="email"], input[name="Email"], #Email', ADMIN_USER).catch(async () => {
    await page.locator('input').nth(0).fill(ADMIN_USER);
  });
  await page.fill('input[type="password"], input[name="Password"], #Password', ADMIN_PASS);
  await page.click('button[type="submit"]');
  await page.waitForTimeout(2500);
  await shot('admin/admin-02-after-login.png');
  for (const path of [
    '/dashboard',
    '/licensing/keys',
    '/commerce/products',
    '/commerce/plans',
    '/commerce/subscriptions',
    '/finance',
    '/support',
    '/audit',
  ]) {
    const slug = path.replace(/\//g, '-').replace(/^-/, '');
    await page.goto(`${ADMIN}${path}`, { waitUntil: 'domcontentloaded', timeout: 30000 }).catch(() => {});
    await page.waitForTimeout(800);
    await shot(`admin/admin-${slug}.png`);
  }
});

writeFileSync(join(OUT, 'capture-report.json'), JSON.stringify(report, null, 2));
console.log(JSON.stringify({ ok: report.errors.length === 0, shots: report.shots.length, errors: report.errors.length, componentCount: report.componentCount, variantCount: report.variantCount }, null, 2));
await browser.close();
process.exit(report.errors.length ? 2 : 0);
