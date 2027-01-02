// Renders tools/package-icons/svg/*.svg into the packages:
//   - icon.png, 512 x 512: the NuGet PackageIcon;
//   - Client/public/assets/package-icon.svg: the icon the Hub's Packages page shows (IUmbfyPackage.Icon);
//   - the section icons some packages already ship (SECTION_ICONS), redrawn at their current size.
//   node tools/package-icons/render.mjs            write the package icons
//   node tools/package-icons/render.mjs --preview  write only tools/package-icons/preview.png (every icon, large and at 32 px)
import { Buffer } from 'node:buffer';
import console from 'node:console';
import { existsSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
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
// Icons a package's own screens already use, kept at their file names so no code refers to a new path.
const SECTION_ICONS = {
  ContentGuard: ['Client/public/assets/umbfy-content-guard-icon.png'],
  SiteTransfer: [
    'Client/public/assets/site-transfer-icon.png',
    ...[16, 24, 32, 48, 128, 256, 512].map((size) => `Client/public/assets/icons/site-transfer-icon-${size}.png`),
    'Client/public/assets/icons/site-transfer-icon.svg',
    'Client/public/assets/icons/site-transfer-icon-sm.svg',
    'assets/icons/site-transfer-icon.png',
    ...[16, 24, 32, 48, 128, 256, 512].map((size) => `assets/icons/site-transfer-icon-${size}.png`),
    'assets/icons/site-transfer-icon.svg',
    'assets/icons/site-transfer-icon-sm.svg',
  ],
};

/** A PNG's width, read from its header (the file being replaced keeps its size). */
function pngWidth(file) {
  return readFileSync(file).readUInt32BE(16);
}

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
  const renderPng = async (svg, size, target) => {
    await page.setViewportSize({ width: size, height: size });
    const sized = svg.replace(/width="\d+" height="\d+"/, `width="${size}" height="${size}"`);
    await page.setContent(`<style>html,body{margin:0;background:transparent}</style>${sized}`);
    await page.locator('svg').screenshot({ path: target, omitBackground: true });
    console.log('wrote', path.relative(root, target));
  };

  for (const n of names) {
    const svg = readFileSync(path.join(svgDir, `${n}.svg`), 'utf8');
    const projectDir = path.join(root, 'src/Extensions', n, `UMBFY.Umbraco.${n}`);
    await renderPng(svg, 512, path.join(projectDir, 'icon.png'));

    // Only a package that registers with the Hub (HubRegistration/) has a card to show it on.
    if (existsSync(path.join(projectDir, 'HubRegistration'))) {
      const hubIcon = path.join(projectDir, 'Client/public/assets/package-icon.svg');
      writeFileSync(hubIcon, svg);
      console.log('wrote', path.relative(root, hubIcon));
    }

    for (const relative of SECTION_ICONS[n] ?? []) {
      const target = path.join(projectDir, relative);
      if (target.endsWith('.svg')) {
        writeFileSync(target, svg);
        console.log('wrote', path.relative(root, target));
      } else {
        await renderPng(svg, pngWidth(target), target);
      }
    }
  }
}
await browser.close();
