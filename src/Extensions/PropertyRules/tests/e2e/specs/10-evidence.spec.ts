/**
 * Screenshots of the real thing, taken from a running backoffice, for the evidence folder
 * the PR links to. Each capture asserts the surface is on the page first: a screenshot of
 * nothing is worse than no screenshot, because it looks like evidence.
 *
 * Nothing here asserts behaviour — the specs beside it do that. Its only job is to produce
 * docs/packages/PropertyRules/evidence/*.png.
 */
import { mkdirSync } from "node:fs";
import { resolve } from "node:path";
import type { Page } from "@playwright/test";
import { CONTENT_URL, DEEP_QUERY, expect, test } from "../helpers/backoffice";
import { IDS } from "../helpers/ids";
import { provisionAll, setPageValues } from "../helpers/provision";

const EVIDENCE = resolve(__dirname, "../../../../../../docs/packages/PropertyRules/evidence");

const run = (page: Page, body: string) =>
  page.evaluate(`(() => { ${DEEP_QUERY}\n${body}\n})()`);

const present = (page: Page, selector: string) =>
  run(page, `return deepQueryAll('${selector}').length;`) as Promise<number>;

async function capture(page: Page, name: string): Promise<void> {
  mkdirSync(EVIDENCE, { recursive: true });
  await page.screenshot({ path: resolve(EVIDENCE, `${name}.png`) });
}

async function openRuleList(page: Page): Promise<void> {
  await page.goto(`/umbraco/section/settings/workspace/document-type/edit/${IDS.journeyCard}`, {
    waitUntil: "load",
  });
  await page.waitForTimeout(8_000);
  await page.locator("uui-tab").filter({ hasText: "Property Rules" }).first().click({ force: true });
  await page.waitForTimeout(5_000);
}

test.beforeEach(async ({ backoffice }) => {
  await provisionAll(backoffice);
});

test("captures the rule manager", async ({ backoffice }) => {
  const { page } = backoffice;
  await openRuleList(page);

  expect(await present(page, "umbfy-property-rules-rule-list")).toBeGreaterThan(0);
  await capture(page, "rule-manager");
});

test("captures the rule editor and the property picker", async ({ backoffice }) => {
  const { page } = backoffice;
  await openRuleList(page);

  await run(
    page,
    `const node = deepQueryAll('uui-ref-node')[0];
     node.dispatchEvent(new CustomEvent('open', { bubbles: true, composed: true }));`,
  );
  await page.waitForTimeout(6_000);

  expect(await present(page, "umbfy-property-rules-rule-editor")).toBeGreaterThan(0);
  await capture(page, "rule-editor");

  // Each target row carries a "— change property" button, which opens the picker.
  const picked = await run(
    page,
    `const view = deepQueryAll('umbfy-property-rules-rule-editor')[0];
     const button = deepQueryAll('uui-button', view)
       .find((b) => (b.getAttribute('label') || '').includes('change property'));
     if (!button) return 'no picker button';
     button.click();
     return 'clicked';`,
  );
  expect(picked).toBe("clicked");
  await page.waitForTimeout(5_000);

  expect(await present(page, "umbfy-property-rules-property-picker")).toBeGreaterThan(0);
  await capture(page, "property-picker");
});

test("captures the content editor and a refused publish", async ({ backoffice }) => {
  const { page } = backoffice;
  // Details is required and empty, which is what makes the publish fail.
  await setPageValues(backoffice, true, null);
  await page.goto(CONTENT_URL(IDS.content), { waitUntil: "load" });
  await page.waitForSelector("umb-property", { timeout: 60_000 });
  await page.waitForTimeout(7_000);

  const aliases = (await run(page, "return deepQueryAll('umb-property').map((p) => p.alias);")) as string[];
  expect(aliases).toContain("details");
  await capture(page, "content-editor");

  await page.locator("uui-button[label='Save and publish']").first().click({ force: true });
  await page.waitForTimeout(5_000);

  // A variant document asks which cultures to publish before it publishes anything.
  const confirmed = await run(
    page,
    `const modal = deepQueryAll('umb-content-publish-modal')[0];
     if (!modal) return 'no publish modal';
     const all = deepQueryAll('uui-checkbox, uui-toggle', modal)[0];
     if (all) all.click();
     const confirm = deepQueryAll('uui-button', modal)
       .find((b) => (b.getAttribute('look') || '') === 'primary');
     if (!confirm) return 'no confirm button';
     confirm.click();
     return 'confirmed';`,
  );
  expect(confirmed).toBe("confirmed");
  await page.waitForTimeout(5_000);

  // Umbraco reports the refusal in a toast: the publish is refused and the draft is kept.
  const notification = (await run(
    page,
    `const parts = [];
     const walk = (node) => {
       if (node.nodeType === Node.TEXT_NODE) { parts.push(node.textContent); return; }
       if (node.shadowRoot) walk(node.shadowRoot);
       for (const child of node.childNodes) walk(child);
     };
     for (const toast of deepQueryAll('uui-toast-notification')) walk(toast);
     return parts.join(' ').replace(/\s+/g, ' ').trim();`,
  )) as string;

  expect(notification, "no refusal was shown").toContain("could not be publi");
  await capture(page, "validation-refused-publish");
});
