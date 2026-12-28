import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest, showcaseUrls } from "../lib/backoffice.mjs";
import { registry, record, kindClassesIn, variantSelectors } from "../lib/acceptance.mjs";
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
      // Chrome and site-level components have no page of their own. The component and every variant it
      // declares is reported: a component with no page is not a component with no variants.
      const reason = "no showcase page carries this component's name";
      rows.push({ project: testInfo.project.name, component: component.id, variant: null, result: "SKIPPED", reason });
      for (const variant of component.variants ?? []) {
        rows.push({ project: testInfo.project.name, component: component.id, variant: variant.id, result: "SKIPPED", reason });
      }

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

    // A variant passes only when an element on this component's page was rendered as this component, in that
    // variant: its own kind class and the variant class on one element. The kind comes from the component's own
    // preview render, because it is not always the last part of the registry id. The variant class alone is
    // never enough: ids such as "split" are shared by several components, and another component's block on the
    // same page then reported a variant of this one as exercised.
    const fallbackKind = (component.id ?? "").split(".").pop();
    let rendered = 0;
    for (const variant of component.variants ?? []) {
      const preview = await api(`umbfy/starter-kit/components/${encodeURIComponent(component.id)}/preview?variant=${encodeURIComponent(variant.id)}`);
      const previewKinds = preview.ok ? kindClassesIn(preview.body, variant.id) : [];
      const selectors = variantSelectors(previewKinds.length > 0 ? previewKinds : [fallbackKind], variant.id);
      let matched = null;
      let count = 0;
      for (const selector of selectors) {
        count = await page.locator(selector).count();
        if (count > 0) { matched = selector; break; }
      }

      rows.push({
        project: testInfo.project.name,
        component: component.id,
        variant: variant.id,
        result: matched ? "PASS" : "SKIPPED",
        reason: matched
          ? `${count} element(s) match ${matched}`
          : `no element matches ${selectors.join(" or ")}: the page does not render this component in this variant`
            + (previewKinds.length > 0 ? "" : " (its preview gave no kind class, so the registry id was used)"),
      });
      if (matched) rendered += 1;
    }

    // A component with a page of its own is one the showcase plan says it demonstrates. If not one of its
    // variants rendered, the page is an empty shell — the block was dropped at install (a fixture with no
    // media, say, which the renderer hides) — and the component is not demonstrated at all. That is a
    // failure, not a skip: a plan claiming a demonstration that is not on the page is the false positive
    // this pass exists to catch (#268).
    if ((component.variants ?? []).length > 0 && rendered === 0) {
      // No variant class matched. Either the page really is an empty shell — the block was dropped at install,
      // a fixture with no media say, which the renderer hides — or this component's blocks carry a different
      // kind class from its registry id (the one Columns component covers the Two and Three Columns blocks).
      // The plan's own scaffolding is text sections, so a page with nothing else on it demonstrates nothing.
      const demonstration = await page.locator(
        ".umbfy-main .umbfy-block.umbfy-component:not(.umbfy-component--text-section)").count();
      if (demonstration === 0) {
        failures.push(
          `${component.id} (${path}): the page carries no block of this component at all — only the `
          + "showcase's own text sections — so nothing on it demonstrates the component");
      }
    }
  }

  record(rows);
  const pass = rows.filter((r) => r.result === "PASS").length;
  const skipped = rows.filter((r) => r.result === "SKIPPED").length;
  testInfo.annotations.push({ type: "acceptance", description: `${pass} pass, ${skipped} reported as not exercised, ${failures.length} failed` });

  expect(rows.length).toBeGreaterThanOrEqual(components.length);
  expect(failures, failures.join("\n")).toEqual([]);
});
