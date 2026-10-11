/**
 * Starter Kit audit screenshots — frontend + backoffice.
 *
 * Requires:
 *   - CleanHost running (SK_BASE, default https://localhost:55119)
 *   - /etc/hosts (or DNS) mapping kit hostnames → 127.0.0.1
 *     agency.localhost saas.localhost local.localhost consultant.localhost blank.localhost
 *
 * Auth note: some Cloud Agent environments redact Bearer tokens in Playwright/CDP.
 * Imports therefore drive umbfy-starter-sites-dashboard Lit state + Create button.
 */
import { chromium } from 'playwright';
import fs from 'fs';
import path from 'path';

const BASE = process.env.SK_BASE || 'https://localhost:55119';
const USER = process.env.SK_USER || 'admin@local.test';
const PASS = process.env.SK_PASS || 'Sk00_1_Val!dation_P@ss1';
const OUT = process.env.SK_OUT || '/opt/cursor/artifacts/screenshots/starter-kit-audit';

fs.mkdirSync(OUT, { recursive: true });

const kits = [
  { id: 'agency', key: 'agency', label: 'Agency', themeId: 'umbfy.theme.studio', theme: 'Studio', siteName: 'Audit Agency', hostname: 'agency.localhost',
    paths: ['/', '/about/', '/contact/', '/services/', '/work/', '/insights/'] },
  { id: 'saas', key: 'saas', label: 'SaaS', themeId: 'umbfy.theme.launch', theme: 'Launch', siteName: 'Audit SaaS', hostname: 'saas.localhost',
    paths: ['/', '/features/', '/pricing/', '/customers/', '/blog/', '/contact-sales/'] },
  { id: 'local-business', key: 'local', label: 'Local', themeId: 'umbfy.theme.harbor', theme: 'Harbor', siteName: 'Audit Local', hostname: 'local.localhost',
    paths: ['/', '/treatments/', '/prices/', '/our-team/', '/news/', '/contact-booking/'] },
  { id: 'consultant', key: 'consultant', label: 'Consultant', themeId: 'umbfy.theme.advisor', theme: 'Advisor', siteName: 'Audit Consultant', hostname: 'consultant.localhost',
    paths: ['/', '/about/', '/services/', '/case-studies/', '/insights/', '/contact/'] },
  { id: 'blank', key: 'blank', label: 'Blank', themeId: 'umbfy.theme.neutral', theme: 'Neutral', siteName: 'Audit Blank', hostname: 'blank.localhost',
    paths: ['/', '/about/', '/contact/'] },
];

function shot(page, name, fullPage = true) {
  const file = path.join(OUT, `${name}.png`);
  return page.screenshot({ path: file, fullPage }).then(() => file);
}

async function login(page) {
  await page.goto(`${BASE}/umbraco`, { waitUntil: 'domcontentloaded', timeout: 120000 });
  await page.locator('input[type="email"], input[name="username"], #username').first().fill(USER);
  await page.locator('input[type="password"], input[name="password"], #password').first().fill(PASS);
  await page.locator('button[type="submit"]').first().click();
  await page.waitForTimeout(8000);
}

async function openStarterSites(page) {
  await page.goto(`${BASE}/umbraco/section/content/dashboard/starter-sites`, {
    waitUntil: 'domcontentloaded',
    timeout: 120000,
  });
  await page.waitForFunction(() => {
    function findDash(root) {
      for (const el of root.querySelectorAll('*')) {
        if (el.tagName === 'UMBFY-STARTER-SITES-DASHBOARD') return true;
        if (el.shadowRoot && findDash(el.shadowRoot)) return true;
      }
      return false;
    }
    return findDash(document);
  }, { timeout: 60000 });
}

async function importViaUi(page, kit) {
  await openStarterSites(page);
  return page.evaluate(async (kit) => {
    function findDash(root) {
      for (const el of root.querySelectorAll('*')) {
        if (el.tagName === 'UMBFY-STARTER-SITES-DASHBOARD') return el;
        if (el.shadowRoot) {
          const hit = findDash(el.shadowRoot);
          if (hit) return hit;
        }
      }
      return null;
    }
    const dash = findDash(document);
    if (!dash?.shadowRoot) return { error: 'dashboard not found' };
    const sr = dash.shadowRoot;
    for (const t of sr.querySelectorAll('uui-tab')) {
      if (/create a website/i.test(t.getAttribute('label') || '')) t.click();
    }
    await new Promise((r) => setTimeout(r, 400));

    const catalog = dash._catalog;
    const kitObj = catalog?.kits?.find(
      (k) => k.id === kit.id || k.name.toLowerCase().includes(kit.label.toLowerCase()),
    );
    if (!kitObj) return { error: 'kit missing from catalog', ids: catalog?.kits?.map((k) => k.id) };
    dash._kitId = kitObj.id;
    const themeObj = catalog.themes.find((t) => t.name.toLowerCase().includes(kit.theme.toLowerCase()));
    dash._themeId = themeObj?.id || kit.themeId || kitObj.defaultThemeId;
    dash._siteName = kit.siteName;
    dash._hostname = kit.hostname;
    dash._createEditorGroup = false;
    dash._result = undefined;
    dash.requestUpdate?.();
    await new Promise((r) => setTimeout(r, 300));

    const btn = [...sr.querySelectorAll('uui-button')].find((b) =>
      /create website/i.test(b.getAttribute('label') || ''),
    );
    if (!btn) return { error: 'no create button' };
    btn.removeAttribute('disabled');
    btn.disabled = false;
    btn.click();

    for (let i = 0; i < 180; i++) {
      await new Promise((r) => setTimeout(r, 1000));
      const r = dash._result;
      if (r) {
        return {
          success: r.success,
          pagesCreated: r.pagesCreated,
          mediaCreated: r.mediaCreated,
          homeKey: r.homeKey,
          error: r.error,
          warnings: r.warnings,
          kitId: dash._kitId,
          themeId: dash._themeId,
        };
      }
    }
    return { timeout: true, kitId: dash._kitId };
  }, kit);
}

async function main() {
  const browser = await chromium.launch({
    headless: true,
    args: ['--ignore-certificate-errors'],
  });
  const context = await browser.newContext({
    ignoreHTTPSErrors: true,
    viewport: { width: 1440, height: 900 },
  });
  const page = await context.newPage();
  const report = { backoffice: [], imports: [], frontend: [], pages: [], issues: [] };

  try {
    await login(page);
    report.backoffice.push(await shot(page, '01-backoffice-after-login', false));

    await openStarterSites(page);
    report.backoffice.push(await shot(page, '02-backoffice-starter-sites', false));

    for (const kit of kits) {
      console.log('Importing', kit.id);
      const result = await importViaUi(page, kit);
      report.imports.push({ kit: kit.id, ...result });
      fs.writeFileSync(path.join(OUT, `import-${kit.id}.json`), JSON.stringify(result, null, 2));
      if (!result.success) {
        report.issues.push(`Import failed for ${kit.id}: ${JSON.stringify(result).slice(0, 300)}`);
      }
      report.backoffice.push(await shot(page, `32-create-${kit.key}`, false));
    }

    await page.goto(`${BASE}/umbraco/section/settings`, { waitUntil: 'domcontentloaded', timeout: 120000 }).catch(() => {});
    await page.waitForTimeout(2000);
    report.backoffice.push(await shot(page, '03-backoffice-settings', false));

    await page.goto(`${BASE}/__umbfy/validation/property-editors/harness`, { waitUntil: 'domcontentloaded' });
    report.frontend.push(await shot(page, '10-property-editor-harness', false));

    const fe = await context.newPage();
    for (const kit of kits) {
      for (const p of kit.paths) {
        const url = `https://${kit.hostname}:${new URL(BASE).port || 443}${p}`;
        try {
          const resp = await fe.goto(url, { waitUntil: 'networkidle', timeout: 60000 });
          const status = resp?.status() || 0;
          const title = await fe.title();
          const slug = p === '/' ? 'home' : p.replace(/^\/|\/$/g, '').replace(/\//g, '__');
          report.pages.push({ kit: kit.id, path: p, status, title });
          if (status >= 200 && status < 400) {
            report.frontend.push(await shot(fe, `fe-${kit.key}-${slug}`));
          }
        } catch (e) {
          report.issues.push(`Frontend ${kit.id}${p}: ${e.message.split('\n')[0]}`);
        }
      }
      await fe.setViewportSize({ width: 390, height: 844 });
      await fe.goto(`https://${kit.hostname}:${new URL(BASE).port || 443}/`, { waitUntil: 'networkidle', timeout: 60000 });
      report.frontend.push(await shot(fe, `fe-${kit.key}-home-mobile`));
      await fe.setViewportSize({ width: 1440, height: 900 });
    }
    await fe.close();

    for (const imp of report.imports) {
      if (!imp.homeKey) continue;
      await page.goto(`${BASE}/umbraco/section/content/workspace/document/edit/${imp.homeKey}`, {
        waitUntil: 'domcontentloaded',
        timeout: 120000,
      }).catch(() => {});
      await page.waitForTimeout(2500);
      report.backoffice.push(await shot(page, `bo-10-doc-${imp.kit}-home`, false));
    }
  } catch (err) {
    report.issues.push(`FATAL: ${err.stack || err.message}`);
  }

  fs.writeFileSync(path.join(OUT, 'report.json'), JSON.stringify(report, null, 2));
  console.log(JSON.stringify({ imports: report.imports.length, frontend: report.frontend.length, backoffice: report.backoffice.length, issues: report.issues }, null, 2));
  await browser.close();
}

main().catch((e) => {
  console.error(e);
  process.exit(1);
});
