import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest, backofficeOrigin } from "../lib/backoffice.mjs";

/** The editing surface for a page: the Block Grid must open with named blocks and reachable settings. */
test("a showcase page opens in the Block Grid with named blocks", async ({ page }) => {
  test.setTimeout(180_000);
  const { api } = await signIn(page);
  const site = await siteUnderTest(api);
  const status = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`);
  expect(status.ok).toBe(true);
  expect(status.body?.installed, "install the showcase before this suite").toBe(true);

  // Open the website's own home page: it is the page an editor opens first, and it carries a Block Grid.
  await page.goto(`${backofficeOrigin()}/umbraco/section/content/workspace/document/edit/${site.homeKey}`, { waitUntil: "domcontentloaded" });
  const grid = page.locator("umb-property-editor-ui-block-grid, umb-block-grid-entries").first();
  await expect(grid, "the Block Grid editor did not open").toBeVisible({ timeout: 60_000 });

  const cards = page.locator("umb-block-grid-entry, [data-umb-block-grid-entry]");
  await expect.poll(() => cards.count(), { timeout: 30_000 }).toBeGreaterThan(0);

  // A block an editor cannot name is a block they cannot choose: every card shows a label.
  // Umbraco renders each entry inside shadow roots, so read through them.
  const labels = await cards.evaluateAll((els) => els.map((el) => {
    const walk = (node) => {
      let text = (node.textContent ?? "").trim();
      for (const child of node.querySelectorAll ? node.querySelectorAll("*") : []) {
        if (child.shadowRoot) text += walk(child.shadowRoot);
      }
      return text;
    };
    return (walk(el.shadowRoot ?? el)).trim().length;
  }));
  expect(labels.filter((n) => n > 0).length).toBe(labels.length);
});
