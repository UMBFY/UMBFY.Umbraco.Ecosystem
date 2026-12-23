/**
 * Two things a backoffice extension is easy to get wrong and hard to notice: how it lays
 * out when the document runs right to left, and whether its modals can be driven from the
 * keyboard without losing the caret.
 *
 * On Umbraco 18 the document direction comes from a localization manifest's
 * `meta.direction`, and Umbraco's own Arabic manifest declares none — so an Arabic
 * backoffice is left-to-right unless something opts in. This package does not opt in
 * either: flipping the whole document, Umbraco's chrome included, is not a package's
 * decision to make. What is verified here is that the package's own surfaces lay out
 * correctly when the document *is* right-to-left, which is the case a site that opts in
 * puts them in.
 */
import type { Page } from "@playwright/test";
import { DEEP_QUERY, expect, test } from "../helpers/backoffice";
import { IDS } from "../helpers/ids";
import { provisionAll } from "../helpers/provision";

const RULE_LIST = "umbfy-property-rules-rule-list";
const RULE_EDITOR = "umbfy-property-rules-rule-editor";

const run = (page: Page, body: string) =>
  page.evaluate(`(() => { ${DEEP_QUERY}\n${body}\n})()`);

async function openRuleList(page: Page): Promise<void> {
  await page.goto(`/umbraco/section/settings/workspace/document-type/edit/${IDS.journeyCard}`, {
    waitUntil: "load",
  });
  await page.waitForTimeout(8_000);
  await page.locator("uui-tab").filter({ hasText: "Property Rules" }).first().click({ force: true });
  await page.waitForTimeout(5_000);
}

test("lays out right to left when the document does", async ({ backoffice }) => {
  await provisionAll(backoffice);
  await openRuleList(backoffice.page);

  // Umbraco leaves the document left-to-right for Arabic, so a right-to-left layout is
  // exercised by setting the direction a site that opts in would set. The Arabic dictionary
  // itself is covered by lang/ar.completeness.test.ts, and spec 05 asserts no raw
  // localization key reaches the screen.
  const layout = await run(
    backoffice.page,
    `document.documentElement.dir = 'rtl';
     const view = deepQueryAll('${RULE_LIST}')[0];
     if (!view) return 'rule list not rendered';
     const overflowing = [];
     for (const element of [view, ...deepQueryAll('uui-box, uui-ref-node, uui-button', view)]) {
       if (element.scrollWidth > element.clientWidth + 2) {
         overflowing.push(element.tagName.toLowerCase() + ' ' + element.scrollWidth + '>' + element.clientWidth);
       }
     }
     const rect = view.getBoundingClientRect();
     return {
       direction: getComputedStyle(view).direction,
       withinViewport: rect.left >= -2 && rect.right <= window.innerWidth + 2,
       overflowing,
     };`,
  );

  expect(layout).toEqual({ direction: "rtl", withinViewport: true, overflowing: [] });

  // And the rule editor, which is where most of the package's own layout lives.
  const opened = await run(
    backoffice.page,
    `const node = deepQueryAll('uui-ref-node')[0];
     if (!node) return 'no rule';
     node.dispatchEvent(new CustomEvent('open', { bubbles: true, composed: true }));
     return 'opened';`,
  );
  expect(opened).toBe("opened");
  await backoffice.page.waitForTimeout(6_000);

  const editor = await run(
    backoffice.page,
    `const view = deepQueryAll('${RULE_EDITOR}')[0];
     if (!view) return 'rule editor not rendered';
     const overflowing = deepQueryAll('uui-box, uui-input, uui-select, uui-button', view)
       .filter((element) => element.scrollWidth > element.clientWidth + 2)
       .map((element) => element.tagName.toLowerCase());
     return { direction: getComputedStyle(view).direction, overflowing };`,
  );

  expect(editor).toEqual({ direction: "rtl", overflowing: [] });
});

test("the rule editor modal keeps the keyboard inside it and gives focus back", async ({
  backoffice,
}) => {
  const { page } = backoffice;
  await provisionAll(backoffice);
  await openRuleList(page);

  // Open the first rule the way the list itself does, from the element the keyboard would
  // have been on.
  const opened = await run(
    page,
    `const node = deepQueryAll('uui-ref-node')[0];
     if (!node) return 'no rule';
     node.focus();
     node.dispatchEvent(new CustomEvent('open', { bubbles: true, composed: true }));
     return 'opened';`,
  );
  expect(opened).toBe("opened");
  await page.waitForTimeout(6_000);

  const inside = () =>
    run(
      page,
      `const deepActive = () => {
         let element = document.activeElement;
         while (element && element.shadowRoot && element.shadowRoot.activeElement) {
           element = element.shadowRoot.activeElement;
         }
         return element;
       };
       const active = deepActive();
       let node = active;
       while (node) {
         if (node.tagName && node.tagName.toLowerCase() === '${RULE_EDITOR}') return true;
         node = node.parentNode instanceof ShadowRoot ? node.parentNode.host : node.parentNode;
       }
       return false;`,
    ) as Promise<boolean>;

  // Tabbing never leaves the modal: a focus trap is what makes a modal usable without a
  // mouse, and without one the caret walks off into the workspace behind it.
  for (let step = 0; step < 12; step++) {
    await page.keyboard.press("Tab");
    await page.waitForTimeout(250);
    expect(await inside(), `focus left the modal after ${step + 1} tabs`).toBe(true);
  }

  await page.keyboard.press("Escape");
  await page.waitForTimeout(3_000);

  const closed = await run(page, `return deepQueryAll('${RULE_EDITOR}').length;`);
  expect(closed).toBe(0);

  // And the caret is back where it was, not on the document body. uui-ref-node focuses the
  // button inside its own shadow root, so the ancestry is what identifies it.
  const restored = (await run(
    page,
    `const deepActive = () => {
       let element = document.activeElement;
       while (element && element.shadowRoot && element.shadowRoot.activeElement) {
         element = element.shadowRoot.activeElement;
       }
       return element;
     };
     const chain = [];
     let node = deepActive();
     while (node) {
       if (node.tagName) chain.push(node.tagName.toLowerCase());
       node = node.parentNode instanceof ShadowRoot ? node.parentNode.host : node.parentNode;
     }
     return chain;`,
  )) as string[];
  expect(restored, JSON.stringify(restored.slice(0, 6))).toContain("uui-ref-node");
});
