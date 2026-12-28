/**
 * Accessibility audit of this package's own surfaces, with axe-core.
 *
 * The scan is scoped to the package's elements rather than to the whole backoffice: a
 * violation in Umbraco's own chrome is not this package's to fix, and reporting it here
 * would make the result meaningless. axe descends open shadow roots, which is what the
 * backoffice renders into.
 *
 * Keyboard reachability and the "never colour alone" rule are checked directly, because
 * axe cannot see either.
 */
import { readFileSync } from "node:fs";
import type { Page } from "@playwright/test";
import { DEEP_QUERY, expect, test } from "../helpers/backoffice";
import { IDS } from "../helpers/ids";
import { provisionAll } from "../helpers/provision";

// axe-core is resolved from the repository's own node_modules, like @playwright/test.
const AXE_SOURCE = readFileSync(require.resolve("axe-core"), "utf8");

interface Violation {
  id: string;
  impact: string | null;
  help: string;
  nodes: number;
}

/**
 * Runs axe over the whole page, then keeps only the findings whose target path names one of
 * this package's own elements.
 *
 * Scoping with axe's own `include` does not work here: the package's elements live several
 * open shadow roots deep, and axe's include takes a shadow path rather than a plain CSS
 * selector. Filtering the results by target gives the same scope without having to spell
 * that path out, and it still excludes Umbraco's own chrome, which is not this package's to
 * fix.
 */
async function auditPackageSurfaces(page: Page, expected: string): Promise<Violation[]> {
  await page.addScriptTag({ content: AXE_SOURCE });

  const { violations, sawTarget } = await page.evaluate(
    async ([marker]) => {
      const axe = (window as unknown as {
        axe: { run: (o: unknown) => Promise<unknown> };
      }).axe;

      const result = (await axe.run({
        // WCAG 2.1 AA, which is the bar the specification sets.
        runOnly: { type: "tag", values: ["wcag2a", "wcag2aa", "wcag21a", "wcag21aa"] },
      })) as {
        violations: {
          id: string;
          impact: string | null;
          help: string;
          nodes: { target: unknown[] }[];
        }[];
      };

      const ours = (target: unknown[]) => JSON.stringify(target).includes("umbfy-property-rules");

      const mapped = result.violations
        .map((violation) => ({
          id: violation.id,
          impact: violation.impact,
          help: violation.help,
          nodes: violation.nodes.filter((node) => ours(node.target)).length,
        }))
        .filter((violation) => violation.nodes > 0);

      // Proves the surface under test was actually on the page: an empty result is only
      // meaningful if there was something there to scan.
      const present = (() => {
        const walk = (root: Document | ShadowRoot): boolean => {
          if (root.querySelector(marker as string)) return true;
          for (const element of root.querySelectorAll("*")) {
            if (element.shadowRoot && walk(element.shadowRoot)) return true;
          }
          return false;
        };
        return walk(document);
      })();

      return { violations: mapped, sawTarget: present };
    },
    [expected] as const,
  );

  expect(sawTarget, `${expected} was not on the page, so the scan proves nothing`).toBe(true);
  return violations as Violation[];
}

test.beforeEach(async ({ backoffice }) => {
  await provisionAll(backoffice);
});

test("the rule list has no WCAG 2.1 AA violations", async ({ backoffice }) => {
  const { page } = backoffice;
  await page.goto(`/umbraco/section/settings/workspace/document-type/edit/${IDS.journeyCard}`, {
    waitUntil: "load",
  });
  await page.waitForTimeout(8_000);
  await page.locator("uui-tab").filter({ hasText: "Property Rules" }).first().click({ force: true });
  await page.waitForTimeout(5_000);

  const violations = await auditPackageSurfaces(page, "umbfy-property-rules-rule-list");
  expect(violations, JSON.stringify(violations, null, 1)).toEqual([]);
});

test("the Settings dashboard has no WCAG 2.1 AA violations", async ({ backoffice }) => {
  const { page } = backoffice;
  await page.goto("/umbraco/section/settings/dashboard/property-rules", { waitUntil: "load" });
  await page.waitForTimeout(6_000);

  const violations = await auditPackageSurfaces(page, "umbfy-property-rules-overview");
  expect(violations, JSON.stringify(violations, null, 1)).toEqual([]);
});

test("the rule editor has no WCAG 2.1 AA violations", async ({ backoffice }) => {
  const { page } = backoffice;
  await page.goto(`/umbraco/section/settings/workspace/document-type/edit/${IDS.journeyCard}`, {
    waitUntil: "load",
  });
  await page.waitForTimeout(8_000);
  await page.locator("uui-tab").filter({ hasText: "Property Rules" }).first().click({ force: true });
  await page.waitForTimeout(5_000);

  // Open the first rule.
  await page.evaluate(`(() => { ${DEEP_QUERY}
    const node = deepQueryAll('uui-ref-node')[0];
    if (node) node.dispatchEvent(new CustomEvent('open', { bubbles: true, composed: true }));
  })()`);
  await page.waitForTimeout(6_000);

  const violations = await auditPackageSurfaces(page, "umbfy-property-rules-rule-editor");
  expect(violations, JSON.stringify(violations, null, 1)).toEqual([]);
});

test("every control in the rule list is reachable by keyboard", async ({ backoffice }) => {
  const { page } = backoffice;
  await page.goto(`/umbraco/section/settings/workspace/document-type/edit/${IDS.journeyCard}`, {
    waitUntil: "load",
  });
  await page.waitForTimeout(8_000);
  await page.locator("uui-tab").filter({ hasText: "Property Rules" }).first().click({ force: true });
  await page.waitForTimeout(5_000);

  // A control the keyboard cannot reach is one a keyboard-only editor cannot use, whatever
  // axe says about its labelling.
  const unreachable = (await page.evaluate(`(() => { ${DEEP_QUERY}
    const view = deepQueryAll('umbfy-property-rules-rule-list')[0];
    if (!view) return ['rule list not rendered'];
    return deepQueryAll('uui-button, uui-input, uui-select, uui-ref-node, uui-toggle', view)
      .filter((element) => {
        if (element.hasAttribute('disabled')) return false;
        const index = element.getAttribute('tabindex');
        return index !== null && Number(index) < 0;
      })
      .map((element) => element.tagName.toLowerCase() + ' ' + (element.getAttribute('label') ?? ''));
  })()`)) as string[];

  expect(unreachable, JSON.stringify(unreachable)).toEqual([]);
});

test("status is given in words, not by colour alone", async ({ backoffice }) => {
  const { page } = backoffice;
  await page.goto(`/umbraco/section/settings/workspace/document-type/edit/${IDS.journeyCard}`, {
    waitUntil: "load",
  });
  await page.waitForTimeout(8_000);
  await page.locator("uui-tab").filter({ hasText: "Property Rules" }).first().click({ force: true });
  await page.waitForTimeout(5_000);

  // Each coloured tag must carry its own text, so a reader who cannot distinguish the
  // colours still learns whether the rule is enabled.
  const colourOnly = (await page.evaluate(`(() => { ${DEEP_QUERY}
    const view = deepQueryAll('umbfy-property-rules-rule-list')[0];
    return deepQueryAll('uui-tag', view)
      .filter((tag) => (tag.textContent || '').trim().length === 0)
      .map((tag) => tag.getAttribute('color') ?? 'tag with no text');
  })()`)) as string[];

  expect(colourOnly, JSON.stringify(colourOnly)).toEqual([]);
});
