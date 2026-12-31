// Renders tools/package-icons/svg/*.svg to each package's 512 x 512 icon.png (the NuGet PackageIcon).
//   node tools/package-icons/render.mjs            write the package icons
//   node tools/package-icons/render.mjs --preview  write only tools/package-icons/preview.png (every icon, large and at 32 px)
import { Buffer } from 'node:buffer';
import console from 'node:console';
import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import path from 'node:path';
import process from 'node:process';
import { fileURLToPath } from 'node:url';

const require = createRequire(import.meta.url);
const { chromium } = require('playwright');

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, '../..');
const svgDir = path.join(here, 'svg');
const preview = process.argv.includes('--preview');
const names = readdirSync(svgDir).filter((f) => f.endsWith('.svg')).map((f) => f.slice(0, -4)).sort();

// A pinned Playwright may not find its own browser on a machine with a shared install: fall back to the
// executable named by PLAYWRIGHT_CHROMIUM_PATH, or the shared /opt/pw-browsers/chromium.
async function launch() {
  try {
    return await chromium.launch();
  } catch (error) {
    const executablePath = process.env.PLAYWRIGHT_CHROMIUM_PATH ?? '/opt/pw-browsers/chromium';
    if (!existsSync(executablePath)) throw error;
    return chromium.launch({ executablePath, args: ['--no-sandbox'] });
  }
}

const browser = await launch();
const page = await browser.newPage({ deviceScaleFactor: 1 });

if (preview) {
  const cells = names
    .map((n) => {
      const svg = readFileSync(path.join(svgDir, `${n}.svg`), 'utf8');
      const uri = `data:image/svg+xml;base64,${Buffer.from(svg).toString('base64')}`;
      return `<figure><img src="${uri}" width="160" height="160"><img src="${uri}" width="32" height="32"><figcaption>${n}</figcaption></figure>`;
    })
    .join('');
  await page.setContent(
    `<style>body{margin:0;padding:24px;display:inline-flex;font:14px system-ui;background:#fff;gap:20px}
     figure{margin:0;display:flex;flex-direction:column;align-items:center;gap:10px}</style>${cells}`,
  );
  await page.locator('body').screenshot({ path: path.join(here, 'preview.png') });
} else {
  await page.setViewportSize({ width: 512, height: 512 });
  for (const n of names) {
    const svg = readFileSync(path.join(svgDir, `${n}.svg`), 'utf8');
    await page.setContent(`<style>html,body{margin:0;background:transparent}</style>${svg}`);
    const target = path.join(root, 'src/Extensions', n, `UMBFY.Umbraco.${n}`, 'icon.png');
    await page.locator('svg').screenshot({ path: target, omitBackground: true });
    console.log('wrote', path.relative(root, target));
  }
}
await browser.close();
