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
 * Requires a running host with Content Studio 0.4.1.
 * Plans only: asserts Page Composer UI mounts and never implies content writes.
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

test.describe("Content Studio M4.2 Page Planning", () => {
  test.beforeEach(async ({ page }) => {
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await ensureWebsiteSelected(page);
  });

  test("AI Workspace mounts Page Composer with plan-only controls", async ({ page }) => {
    await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
    await expect(page.locator("umbfy-content-studio-ai-workspace").first()).toBeVisible({
      timeout: 60_000,
    });

    // Advance to operation step where Page Composer is embedded.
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
    await expect(page.locator('[data-testid="cs-page-composer-generate"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-brief"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-connection"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-pick-document"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-business-context"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-improve-deferred"]').first()).toBeVisible();

    // Plan-only: no publish / create-page CTAs in the composer surface.
    await expect(page.locator('[data-testid="cs-page-composer"]')).not.toContainText(/publish/i);
    await expect(page.locator('[data-testid="cs-page-composer"]')).not.toContainText(/create page/i);

    await shot(page, "m42-page-composer-mounted");
  });
});
