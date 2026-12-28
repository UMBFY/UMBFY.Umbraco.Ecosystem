import { test, expect } from "@playwright/test";
import { signIn, openBackoffice } from "../lib/backoffice.mjs";

/**
 * The backoffice half: the package's dashboards must load inside Umbraco, its property editors must all be
 * known to the server, and the recently added visual pickers must actually be served as modules.
 */
test.describe("Backoffice", () => {
  test.describe.configure({ mode: "serial" });

  // Setting up websites is a tab of Umbraco's own Content section; the management pages are in the UMBFY section.
  const dashboards = [
    ["section/content/dashboard/getting-started", "umbfy-sk-getting-started"],
    ["section/content/dashboard/starter-sites", "umbfy-starter-sites-dashboard"],
    ["section/umbfy/starter-kit/form-submissions", "umbfy-sk-form-submissions"],
    ["section/umbfy/starter-kit/licence", "umbfy-sk-licence-page"],
    ["section/umbfy/starter-kit/installation", "umbfy-sk-installation-page"],
  ];

  test("the Starter Kit dashboards load inside Umbraco @critical", async ({ page }) => {
    const errors = [];
    page.on("pageerror", (e) => errors.push(String(e)));
    page.on("console", (m) => { if (m.type() === "error") errors.push(m.text()); });
    await signIn(page);

    for (const [pathname, tag] of dashboards) {
      await openBackoffice(page, pathname);
      // The dashboard is a custom element: it has rendered once it puts something on the page.
      await expect(page.locator(tag).first(), `${pathname} did not render ${tag}`).toBeAttached({ timeout: 45_000 });
      // Attached is not rendered: the element must also put something on the screen.
      await expect(page.locator(`${tag} >> visible=true`).first(), `${pathname} rendered nothing visible`).toBeVisible({ timeout: 30_000 });
    }
    // Each full navigation re-bootstraps Umbraco's auth client, which retries its token endpoint and logs a 400.
    // That is Umbraco's own sign-in noise, not the package's: everything else must be silent.
    const noise = /favicon|ResizeObserver|UmbAuthClient|status of 400/i;
    expect(errors.filter((e) => !noise.test(e))).toEqual([]);
  });

  test("the visual pickers are the editor Umbraco will render for their properties", async ({ page }) => {
    const { api } = await signIn(page);
    const catalog = await api("umbfy/starter-kit/property-editors/catalog");
    expect(catalog.ok).toBe(true);
    const items = catalog.body?.items ?? catalog.body ?? [];
    expect(items.length).toBeGreaterThan(30);

    // The four pickers added most recently are choice sets of the Visual Choice editor, so the acceptance is
    // that each data type is bound to that editor with its own set of pictures. A dropdown here is the
    // regression this guards: the editor alias and the set id both have to be right.
    const wanted = new Map([
      ["UMBFY - Spacer Size", "spacer-size"],
      ["UMBFY - Mega Menu Columns", "mega-columns"],
      ["UMBFY - Mega Menu Width", "mega-width"],
      ["UMBFY - Newsletter Name Fields", "newsletter-names"],
    ]);

    // Each name is searched on its own: the package ships well over 200 "UMBFY -" data types, so one search
    // for the prefix returned the first page and a picker past it read as "not installed".
    for (const [name, visual] of wanted) {
      const found = await api(`item/data-type/search?query=${encodeURIComponent(name)}&take=50`);
      expect(found.ok, `data type search failed: ${found.status}`).toBe(true);
      const hit = (found.body?.items ?? []).find((i) => (i.name ?? "") === name);
      expect(hit, `${name} is not installed`).toBeTruthy();
      const detail = await api(`data-type/${hit.id}`);
      expect(detail.ok, `${name} did not load`).toBe(true);
      expect(detail.body.editorUiAlias, `${name} does not use the Visual Choice editor`)
        .toBe("Umbfy.StarterKit.PropertyEditorUi.VisualChoice");
      const config = (detail.body.values ?? []).find((v) => v.alias === "visual");
      expect(config?.value, `${name} does not carry the ${visual} pictures`).toBe(visual);
    }
  });
});
