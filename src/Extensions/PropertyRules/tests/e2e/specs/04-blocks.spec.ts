/**
 * Block contexts: a Journey Card inside a Block List, the same inside a Block Grid, a card
 * nested inside a Journey Section's own Block List, and a card used as a block's settings
 * element type. Each resolves on its own.
 */
import type { Page } from "@playwright/test";
import {
  CONTENT_URL,
  DEEP_QUERY,
  expect,
  innermostBlock,
  test,
  toggleInBlock,
} from "../helpers/backoffice";
import { IDS } from "../helpers/ids";
import { provisionAll, setPageValues } from "../helpers/provision";

const LINK_FIELDS = ["link", "linkTitle", "linkIcon"];

async function openPage(page: Page): Promise<void> {
  await page.goto(CONTENT_URL(IDS.content), { waitUntil: "load" });
  await page.waitForSelector("umb-property", { timeout: 60_000 });
  await page.waitForTimeout(6_000);
}

/** Adds a block to one of the page's block editors and waits for its workspace. */
async function addBlock(page: Page, label: string, which: "first" | "last"): Promise<void> {
  const add = page.locator('[label="Add content"]');
  await (which === "first" ? add.first() : add.last()).click({ force: true });
  await page.waitForTimeout(2_500);
  await page
    .locator("uui-card-block-type, umb-block-type-card")
    .filter({ hasText: label })
    .first()
    .click({ force: true });
  await page.waitForTimeout(5_000);
}

/**
 * Clicks the create button of the nested Block List inside the open block workspace. The
 * nested editor renders it as an unlabelled button beside "Paste from clipboard", not as
 * the page-level "Add content" button.
 */
async function addNestedCard(page: Page): Promise<string> {
  const clicked = (await page.evaluate(`(() => { ${DEEP_QUERY}
    const views = deepQueryAll('umb-block-workspace-view-edit')
      .filter((v) => deepQueryAll('umb-property', v).length > 0);
    const view = views[views.length - 1];
    if (!view) return 'no view';
    const cards = deepQueryAll('umb-property', view).find((p) => (p.alias ?? '') === 'cards');
    if (!cards) return 'no cards property';
    const group = deepQueryAll('uui-button-group', cards)[0];
    const buttons = deepQueryAll('uui-button', group ?? cards)
      .filter((b) => (b.getAttribute('label') || '') !== 'Paste from clipboard');
    if (!buttons.length) return 'no create button';
    buttons[0].click();
    return 'clicked';
  })()`)) as string;

  if (clicked !== "clicked") return clicked;

  await page.waitForTimeout(2_500);
  await page
    .locator("uui-card-block-type, umb-block-type-card")
    .filter({ hasText: "Journey Card" })
    .last()
    .click({ force: true });
  await page.waitForTimeout(6_000);
  return "clicked";
}

test.beforeEach(async ({ backoffice }) => {
  await provisionAll(backoffice);
  await setPageValues(backoffice, false, null);
});

test("resolves inside a Block List block", async ({ backoffice }) => {
  const { page } = backoffice;
  await openPage(page);
  await addBlock(page, "Journey Card", "first");

  const before = await innermostBlock(page);
  expect(before.depth).toBe(1);
  for (const field of LINK_FIELDS) expect(before.properties).not.toContain(field);

  expect(await toggleInBlock(page, "displayLink")).toBe("clicked");
  await page.waitForTimeout(3_000);

  const after = await innermostBlock(page);
  for (const field of LINK_FIELDS) expect(after.properties).toContain(field);
  expect(backoffice.consoleErrors()).toEqual([]);
});

test("resolves inside a Block Grid block", async ({ backoffice }) => {
  const { page } = backoffice;
  await openPage(page);
  await addBlock(page, "Journey Card", "last");

  const before = await innermostBlock(page);
  for (const field of LINK_FIELDS) expect(before.properties).not.toContain(field);

  expect(await toggleInBlock(page, "displayLink")).toBe("clicked");
  await page.waitForTimeout(3_000);

  const after = await innermostBlock(page);
  for (const field of LINK_FIELDS) expect(after.properties).toContain(field);
});

test("resolves in a block nested inside another block", async ({ backoffice }) => {
  const { page } = backoffice;
  await openPage(page);
  await addBlock(page, "Journey Section", "first");

  const section = await innermostBlock(page);
  expect(section.properties).toEqual(["heading", "cards"]);

  expect(await addNestedCard(page)).toBe("clicked");

  const nested = await innermostBlock(page);
  // Two block workspaces are mounted at once, and the inner one is a different dataset.
  expect(nested.depth).toBe(2);
  for (const field of LINK_FIELDS) expect(nested.properties).not.toContain(field);

  expect(await toggleInBlock(page, "displayLink")).toBe("clicked");
  await page.waitForTimeout(3_000);

  const after = await innermostBlock(page);
  for (const field of LINK_FIELDS) expect(after.properties).toContain(field);

  // The outer workspace is untouched by what happened in the inner one.
  const outer = (await page.evaluate(`(() => { ${DEEP_QUERY}
    const views = deepQueryAll('umb-block-workspace-view-edit')
      .filter((v) => deepQueryAll('umb-property', v).length > 0);
    return deepQueryAll('umb-property', views[0]).map((p) => p.alias);
  })()`)) as string[];
  expect(outer).toEqual(["heading", "cards"]);
});

test("resolves in a block's settings element type", async ({ backoffice }) => {
  const { page } = backoffice;
  await openPage(page);
  await addBlock(page, "Journey Section", "first");

  await page.locator("uui-tab").filter({ hasText: "Settings" }).last().click({ force: true });
  await page.waitForTimeout(3_500);

  const before = await innermostBlock(page);
  for (const field of LINK_FIELDS) expect(before.properties).not.toContain(field);

  expect(await toggleInBlock(page, "displayLink")).toBe("clicked");
  await page.waitForTimeout(3_000);

  const after = await innermostBlock(page);
  for (const field of LINK_FIELDS) expect(after.properties).toContain(field);
});
