import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest, showcaseUrls } from "../lib/backoffice.mjs";
import { registry, record } from "../lib/acceptance.mjs";
import { open } from "../lib/site.mjs";

/**
 * The acceptance pass. The case list comes from the running host's component registry, never from a list
 * kept here, and every registered component and variant ends with PASS, FAIL or SKIPPED-with-a-reason.
 */
test("every registered component has an explicit acceptance result", async ({ page }, testInfo) => {
  test.setTimeout(900_000);
  const { api } = await signIn(page);
  const site = await siteUnderTest(api);
  const components = await registry(api);

  const install = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`, { method: "POST" });
  expect(install.ok, JSON.stringify(install.body)).toBe(true);

  // Ask the site for the URL of every showcase page, by name. Slugging a component's name here would
  // test the slug rule rather than the site: Umbraco writes "Content + Media" as content-plus-media.
  const urls = await showcaseUrls(api, site.homeKey);
  expect(urls.size, "the showcase has no component pages").toBeGreaterThan(10);

  const rows = [];
  const failures = [];
  for (const component of components) {
    const path = urls.get((component.name ?? "").toLowerCase());
    if (!path) {
      // Chrome and site-level components have no page of their own; the gap is reported, never dropped.
      rows.push({ project: testInfo.project.name, component: component.id, variant: null, result: "SKIPPED", reason: "no showcase page carries this component's name" });
      continue;
    }

    const { status, errors } = await open(page, path);
    const blocks = status === 200 ? await page.locator(".umbfy-block").count() : 0;
    const ok = status === 200 && blocks > 0 && errors.length === 0;
    rows.push({
      project: testInfo.project.name,
      component: component.id,
      variant: null,
      result: ok ? "PASS" : "FAIL",
      reason: ok ? `${blocks} blocks rendered at ${path}` : `HTTP ${status}, ${blocks} blocks, ${errors.join(" | ")}`,
    });
    if (!ok) { failures.push(`${component.id} (${path}): HTTP ${status}, ${blocks} blocks ${errors.join(" | ")}`); continue; }

    const body = await page.content();
    for (const variant of component.variants ?? []) {
      const shown = body.includes(`>${variant.id}<`) || body.includes(`--variant-${variant.id}`) || body.includes(`--${variant.id}`);
      rows.push({
        project: testInfo.project.name,
        component: component.id,
        variant: variant.id,
        result: shown ? "PASS" : "SKIPPED",
        reason: shown ? "rendered on the component's page" : "the page does not name or mark this variant",
      });
    }
  }

  record(rows);
  const pass = rows.filter((r) => r.result === "PASS").length;
  const skipped = rows.filter((r) => r.result === "SKIPPED").length;
  testInfo.annotations.push({ type: "acceptance", description: `${pass} pass, ${skipped} reported as not exercised, ${failures.length} failed` });

  expect(rows.length).toBeGreaterThanOrEqual(components.length);
  expect(failures, failures.join("\n")).toEqual([]);
});
