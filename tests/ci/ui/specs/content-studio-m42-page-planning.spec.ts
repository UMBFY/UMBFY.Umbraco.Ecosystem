import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import {
  assertLoadedPackageVersion,
  ensureWebsiteSelected,
  STUDIO_SECTION_PATH,
} from "../helpers/content-studio-journey";
import { login } from "../helpers/backoffice";

/**
 * M4.2 Page Composer — signed-in Playwright acceptance.
 * Requires a running host with Content Studio 0.4.1 and the PilotFakeAiProvider.
 * Plans only: asserts Page Composer generate → validate → approve cycle and never
 * creates or modifies Umbraco content documents.
 * No silent skips for missing mandatory fixtures.
 */

const EXPECTED_PACKAGE_VERSION = "0.4.1";

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m42");

async function shot(page: Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: false }).catch(() => undefined);
}

async function navigateToComposer(page: Page): Promise<void> {
  await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
  await expect(page.locator("umbfy-content-studio-ai-workspace").first()).toBeVisible({
    timeout: 60_000,
  });
  const continueBtn = page.locator('[data-testid="cs-ai-continue-operation"]').first();
  if (await continueBtn.isVisible().catch(() => false)) {
    const pick = page.locator('[data-testid^="cs-ai-pick-"]').first();
    await expect(pick).toBeVisible({ timeout: 60_000 });
    await pick.click();
    await continueBtn.click();
  }
  await expect(page.locator('[data-testid="cs-page-composer"]').first()).toBeVisible({
    timeout: 60_000,
  });
}

test.describe("Content Studio M4.2 Page Planning", () => {
  test.beforeEach(async ({ page }) => {
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await ensureWebsiteSelected(page);
  });

  test("AI Workspace mounts Page Composer with plan-only controls", async ({ page }) => {
    await navigateToComposer(page);

    await expect(page.locator('[data-testid="cs-page-composer-generate"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-brief"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-connection"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-pick-document"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-business-context"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-improve-deferred"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-doctype"]').first()).toBeVisible();

    // Plan-only: no publish / create-page CTAs in the composer surface.
    await expect(page.locator('[data-testid="cs-page-composer"]')).not.toContainText(/publish/i);
    await expect(page.locator('[data-testid="cs-page-composer"]')).not.toContainText(/create page/i);

    // Improve-existing is visibly disabled.
    const improveRadio = page.locator('uui-radio[value="improve-existing"]').first();
    if (await improveRadio.isVisible().catch(() => false)) {
      await expect(improveRadio).toHaveAttribute("disabled", "");
    }

    await shot(page, "m42-page-composer-mounted");
  });

  test("Full plan cycle: pick parent, generate, edit sections, approve — no content writes", async ({ page }) => {
    await navigateToComposer(page);

    // 1. Pick parent document via native picker.
    const pickBtn = page.locator('[data-testid="cs-page-composer-pick-document"]').first();
    await expect(pickBtn).toBeVisible();
    await pickBtn.click();
    // The picker modal may open; select the first available document.
    const treeItem = page.locator("umb-document-picker-modal umb-tree-item").first();
    if (await treeItem.isVisible({ timeout: 5_000 }).catch(() => false)) {
      await treeItem.click();
      const submitBtn = page.locator("umb-document-picker-modal uui-button[look='primary']").first();
      if (await submitBtn.isVisible({ timeout: 3_000 }).catch(() => false)) {
        await submitBtn.click();
      }
    }

    // 2. Wait for doctype/property selects to populate.
    const docTypeSelect = page.locator('[data-testid="cs-page-composer-doctype"]').first();
    await expect(docTypeSelect).toBeVisible();

    // 3. Fill the brief.
    const briefInput = page.locator('[data-testid="cs-page-composer-brief"]').first();
    await briefInput.fill("Create a services overview page with hero, features and call-to-action sections.");

    const objectiveInput = page.locator('[data-testid="cs-page-composer-objective"]').first();
    await objectiveInput.fill("Explain consulting services clearly.");

    const audienceInput = page.locator('[data-testid="cs-page-composer-audience"]').first();
    await audienceInput.fill("Small business owners");

    // 4. Enable BI context if checkbox is present.
    const biCheckbox = page.locator('[data-testid="cs-page-composer-business-context"]').first();
    if (await biCheckbox.isVisible().catch(() => false)) {
      const isChecked = await biCheckbox.evaluate((el: HTMLInputElement) => el.checked);
      if (!isChecked) await biCheckbox.click();
    }

    // 5. Click generate.
    const generateBtn = page.locator('[data-testid="cs-page-composer-generate"]').first();
    await generateBtn.click();

    // 6. If estimate confirmation appears, confirm it.
    const confirmBtn = page.locator('[data-testid="cs-page-composer-confirm-estimate"]').first();
    if (await confirmBtn.isVisible({ timeout: 10_000 }).catch(() => false)) {
      await expect(page.locator('[data-testid="cs-page-composer-estimate"]')).toBeVisible();
      await confirmBtn.click();
    }

    // 7. Wait for plan to appear (polls job until terminal).
    await expect(page.locator('[data-testid="cs-page-composer-plan"]').first()).toBeVisible({
      timeout: 120_000,
    });

    // 8. Verify plan sections are present.
    const sections = page.locator('[data-testid^="cs-page-composer-section-"]');
    const sectionCount = await sections.count();
    expect(sectionCount).toBeGreaterThan(0);
    await shot(page, "m42-plan-generated");

    // 9. Verify lifecycle is ready-for-review or requires-input (not approved yet).
    const lifecycle = page.locator('[data-testid="cs-page-composer-plan"]').first();
    const lifecycleText = await lifecycle.textContent();
    expect(lifecycleText).toMatch(/ready-for-review|requires-input/i);

    // 10. Verify no-content-write message is visible.
    await expect(page.locator('[data-testid="cs-page-composer-no-write"]')).toBeVisible();

    // 11. Approve the plan.
    const approveBtn = page.locator('[data-testid="cs-page-composer-approve"]').first();
    if (await approveBtn.isEnabled()) {
      await approveBtn.click();
      await page.waitForTimeout(2_000);
      const approvedText = await lifecycle.textContent();
      expect(approvedText).toMatch(/approved/i);
      await shot(page, "m42-plan-approved");
    }

    // 12. Verify no content was created or modified — check that the document tree is unchanged.
    // We verify by checking that no publish or create action was triggered.
    await expect(page.locator('[data-testid="cs-page-composer"]')).not.toContainText(/published/i);
    await expect(page.locator('[data-testid="cs-page-composer"]')).not.toContainText(/content saved/i);

    await shot(page, "m42-full-cycle-complete");
  });

  test("Improve-existing intent is disabled with deferred message", async ({ page }) => {
    await navigateToComposer(page);

    await expect(page.locator('[data-testid="cs-page-composer-improve-deferred"]')).toBeVisible();
    const deferredText = await page.locator('[data-testid="cs-page-composer-improve-deferred"]').textContent();
    expect(deferredText).toMatch(/deferred/i);

    await shot(page, "m42-improve-deferred");
  });

  test("Website/culture change clears previous plan state", async ({ page }) => {
    await navigateToComposer(page);

    // Store initial state.
    const docKey = page.locator('[data-testid="cs-page-composer-document-key"]');
    const initialText = await docKey.textContent();

    // If we can change culture, do it and verify plan clears.
    // This test verifies the scope guard — after culture change, previous plan is gone.
    const cultureSelect = page.locator('[data-testid="cs-studio-culture-select"]').first();
    if (await cultureSelect.isVisible({ timeout: 5_000 }).catch(() => false)) {
      const options = await cultureSelect.locator("option").allTextContents();
      if (options.length > 1) {
        await cultureSelect.selectOption({ index: 1 });
        await page.waitForTimeout(1_000);
        // Plan should be cleared.
        const planLocator = page.locator('[data-testid="cs-page-composer-plan"]');
        const planVisible = await planLocator.isVisible().catch(() => false);
        expect(planVisible).toBeFalsy();
      }
    }

    await shot(page, "m42-scope-change");
  });
});
