import { test, expect } from "@playwright/test";
import { mkdirSync, writeFileSync } from "node:fs";
import { join } from "node:path";
import { signIn, siteUnderTest, showcaseUrls } from "../lib/backoffice.mjs";
import { open } from "../lib/site.mjs";

/**
 * #265: the human visual pass. One picture of every component design the Component Showcase demonstrates, and an
 * index.html contact sheet to look through them, so a person can sign off every variant on a release candidate
 * without opening 44 pages. It asserts only that the pages answer and that each picture was taken; whether a design
 * looks right is the reviewer's call, which is why it is opt-in:
 *
 *   UMBFY_QA_VARIANT_GALLERY=1 npx playwright test --config tests/qa/playwright.config.mjs --trace off \
 *     --no-deps tests/qa/suites/21-variant-gallery.spec.mjs --project desktop-1440
 *
 * Output: artifacts/starter-kit/qa/variants/<project>/ (one PNG per component and variant, index.html, gallery.json).
 * Site chrome (header, footer, navigation designs) is chosen in Site Settings, one design at a time, so it is not here.
 */
test("every demonstrated component design has a picture to review", async ({ page }, testInfo) => {
  test.skip(!process.env.UMBFY_QA_VARIANT_GALLERY, "opt-in: set UMBFY_QA_VARIANT_GALLERY=1");
  test.setTimeout(1_800_000);

  const { api } = await signIn(page);
  const site = await siteUnderTest(api);
  const urls = await showcaseUrls(api, site.homeKey);
  expect(urls.size, "the showcase has no component pages").toBeGreaterThan(10);

  const out = join("artifacts", "starter-kit", "qa", "variants", testInfo.project.name);
  mkdirSync(out, { recursive: true });
  const shots = new Map();
  const failures = [];

  for (const path of new Set(urls.values())) {
    const { status, errors } = await open(page, path);
    if (status !== 200) {
      failures.push(`${path}: HTTP ${status}`);
      continue;
    }

    // The floating Back to top button belongs to the page, not to the block under it.
    await page.addStyleTag({ content: ".umbfy-back-to-top{visibility:hidden!important}" });
    const blocks = page.locator(".umbfy-main .umbfy-block.umbfy-component[data-umbfy-component][data-umbfy-variant]");
    const count = await blocks.count();
    for (let i = 0; i < count; i += 1) {
      const block = blocks.nth(i);
      const component = await block.getAttribute("data-umbfy-component");
      const variant = await block.getAttribute("data-umbfy-variant");
      const key = `${component}/${variant}`;
      if (!component || !variant || shots.has(key)) continue;

      const file = `${component}--${variant}.png`.replace(/[^a-z0-9.-]+/gi, "-");
      await block.scrollIntoViewIfNeeded();
      // Motion settles before the picture; a block taller than two screens is cut, not stitched.
      await page.waitForTimeout(400);
      const box = await block.boundingBox();
      if (!box || box.height < 1) {
        failures.push(`${key} at ${path}: the block has no size`);
        continue;
      }

      await block.screenshot({ path: join(out, file), animations: "disabled" }).catch(async () => {
        await page.screenshot({ path: join(out, file), clip: { ...box, height: Math.min(box.height, 1800) } });
      });
      shots.set(key, { component, variant, path, file, errors });
    }
  }

  const entries = [...shots.values()].sort((a, b) => (a.component + a.variant).localeCompare(b.component + b.variant));
  writeFileSync(join(out, "gallery.json"), JSON.stringify({ project: testInfo.project.name, entries, failures }, null, 2));
  const escape = (value) => String(value).replace(/[&<>"]/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;" })[c]);
  const groups = Map.groupBy(entries, (entry) => entry.component);
  writeFileSync(join(out, "index.html"), `<!DOCTYPE html><html lang="en"><head><meta charset="utf-8">
<title>Starter Kit designs: ${escape(testInfo.project.name)}</title>
<style>body{font:14px system-ui,sans-serif;margin:24px;color:#1b1b1b}h2{margin:32px 0 8px}figure{margin:0 0 24px}
img{max-width:100%;border:1px solid #d0d0d0}figcaption{margin:4px 0;color:#555}figcaption b{color:#1b1b1b}</style></head><body>
<h1>Starter Kit designs (${entries.length}), ${escape(testInfo.project.name)}</h1>
${[...groups].map(([component, list]) => `<h2>${escape(component)}</h2>${list.map((e) => `<figure><figcaption><b>${escape(e.variant)}</b> · ${escape(e.path)}${e.errors.length ? ` · console: ${escape(e.errors.join(" | "))}` : ""}</figcaption><img loading="lazy" src="${escape(e.file)}" alt="${escape(component)} ${escape(e.variant)}"></figure>`).join("")}`).join("\n")}
</body></html>`);

  testInfo.annotations.push({ type: "gallery", description: `${entries.length} designs in ${out}` });
  expect(failures, failures.join("\n")).toEqual([]);
  expect(entries.length).toBeGreaterThan(100);
});
