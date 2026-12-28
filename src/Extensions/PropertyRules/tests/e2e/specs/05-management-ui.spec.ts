/**
 * The administrator-facing surfaces: the Property Rules tab on a content type workspace,
 * the Settings dashboard, and culture variance in split view.
 */
import type { Page } from "@playwright/test";
import { CONTENT_URL, DEEP_QUERY, expect, test } from "../helpers/backoffice";
import { IDS } from "../helpers/ids";
import { provisionAll, setPageValues } from "../helpers/provision";

const run = (page: Page, body: string) =>
  page.evaluate(`(() => { ${DEEP_QUERY}\n${body}\n})()`);

/**
 * All the visible text of a component, gathered across nested shadow roots. The backoffice
 * renders most strings inside <umb-localize>, whose text lives in its own shadow root, so
 * reading the host's textContent alone comes back empty.
 */
const textOf = (page: Page, element: string) =>
  run(
    page,
    `const view = deepQueryAll('${element}')[0];
     if (!view) return null;
     const parts = [];
     const walk = (node) => {
       if (node.nodeType === Node.TEXT_NODE) { parts.push(node.textContent); return; }
       if (node.shadowRoot) walk(node.shadowRoot);
       for (const child of node.childNodes) walk(child);
     };
     walk(view);
     return parts.join(' ').replace(/\\s+/g, ' ').trim();`,
  ) as Promise<string | null>;

test.beforeEach(async ({ backoffice }) => {
  await provisionAll(backoffice);
});

test("adds a Property Rules tab to the content type workspace", async ({ backoffice }) => {
  const { page } = backoffice;
  await page.goto(`/umbraco/section/settings/workspace/document-type/edit/${IDS.journeyCard}`, {
    waitUntil: "load",
  });
  await page.waitForTimeout(8_000);

  const tabs = (await run(
    page,
    "return deepQueryAll('uui-tab').map((t) => (t.textContent || '').trim()).filter(Boolean);",
  )) as string[];
  expect(tabs).toContain("Property Rules");

  await page.locator("uui-tab").filter({ hasText: "Property Rules" }).first().click({ force: true });
  await page.waitForTimeout(5_000);

  // Each rule is a uui-ref-node carrying its name and its condition in words. Those are
  // attributes rendered inside that component's own shadow root, so they are read from the
  // attributes rather than from the list's text.
  const rows = (await run(
    page,
    `return deepQueryAll('uui-ref-node').map((node) => ({
       name: node.getAttribute('name'),
       detail: node.getAttribute('detail'),
     }));`,
  )) as { name: string | null; detail: string | null }[];

  const rule = rows.find((row) => row.name === "Show link fields when Display Link is on");
  expect(rule, `rules listed: ${JSON.stringify(rows)}`).toBeTruthy();
  // The condition is given in words, not as raw JSON or a localization key.
  expect(rule?.detail).toBe("displayLink is true");

  const listed = await textOf(page, "umbfy-property-rules-rule-list");
  expect(listed).not.toMatch(/umbfyPropertyRules_[a-zA-Z]+/);
});

test("reports rule health on the Settings dashboard", async ({ backoffice }) => {
  const { page } = backoffice;
  await page.goto("/umbraco/section/settings/dashboard/property-rules", { waitUntil: "load" });
  await page.waitForTimeout(6_000);

  const overview = await textOf(page, "umbfy-property-rules-overview");
  expect(overview).toBeTruthy();
  expect(overview).not.toMatch(/umbfyPropertyRules_[a-zA-Z]+/);
  expect(backoffice.consoleErrors()).toEqual([]);
});

test("resolves each culture on its own in split view", async ({ backoffice }) => {
  const { page } = backoffice;
  await setPageValues(backoffice, false, null);
  await page.goto(CONTENT_URL(IDS.content), { waitUntil: "load" });
  await page.waitForSelector("umb-property", { timeout: 60_000 });
  await page.waitForTimeout(7_000);

  // The split-view button lives inside the variant selector, so open that first.
  await run(
    page,
    `const selector = deepQueryAll('uui-button, button').find((b) =>
       (b.getAttribute('label') || '') === 'Open version selector'
       || (b.getAttribute('label') || '').includes('English (United States)'));
     if (selector) selector.click();`,
  );
  await page.waitForTimeout(2_500);

  const opened = await run(
    page,
    `const button = deepQueryAll('uui-button').find((b) =>
       (b.getAttribute('label') || '').includes('split view'));
     if (!button) return 'not found';
     button.click();
     return 'clicked';`,
  );
  expect(opened).toBe("clicked");
  await page.waitForTimeout(6_000);

  const both = (await run(page, "return deepQueryAll('umb-property').map((p) => p.alias);")) as string[];
  // Two columns of the same four properties, neither showing details.
  expect(both.filter((alias) => alias === "showDetails")).toHaveLength(2);
  expect(both).not.toContain("details");

  await run(
    page,
    `const property = deepQueryAll('umb-property').find((p) => p.alias === 'showDetails');
     deepQueryAll('uui-toggle', property)[0].click();`,
  );
  await page.waitForTimeout(3_000);

  const after = (await run(page, "return deepQueryAll('umb-property').map((p) => p.alias);")) as string[];
  // Exactly one column gained the property: the other culture is unaffected.
  expect(after.filter((alias) => alias === "details")).toHaveLength(1);
});
