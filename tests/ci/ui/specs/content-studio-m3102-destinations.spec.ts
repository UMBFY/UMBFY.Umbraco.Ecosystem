import { expect, test } from "@playwright/test";
import { login } from "../helpers/backoffice.js";
import { openAiStudio } from "../helpers/content-studio.js";
import {
  expectOverviewReady,
  expectStudioNavVisible,
  openStudioSection,
  selectStudioCulture,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
} from "../helpers/content-studio-studio.js";
import path from "node:path";
import fs from "node:fs";

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m3102");

async function shot(page: import("@playwright/test").Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: true });
}

test.describe("Content Studio M3.10.2 dedicated destinations", () => {
  test("dedicated destinations, context switch, themes, workspace views", async ({ page }) => {
    test.setTimeout(360_000);
    await login(page);
    await openStudioSection(page, "overview");
    await expectStudioNavVisible(page);
    await expectOverviewReady(page);
    await shot(page, "01-overview");

    await page.goto(`${STUDIO_SECTION_PATH}/view/content-explorer`);
    await expect(page.locator('[data-testid="cs-content-explorer"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "02-content-explorer");

    await page.goto(`${STUDIO_SECTION_PATH}/view/health`);
    await expect(page.locator('[data-testid="cs-health-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "03-health-workspace");

    await page.goto(`${STUDIO_SECTION_PATH}/view/business-brand`);
    await expect(page.locator('[data-testid="cs-business-brand"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "04-business-brand");

    await page.goto(`${STUDIO_SECTION_PATH}/view/knowledge`);
    await expect(page.locator('[data-testid="cs-knowledge-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "05-knowledge");

    await page.goto(`${STUDIO_SECTION_PATH}/view/settings`);
    await expect(page.locator('[data-testid="cs-settings-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "06-settings");

    await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
    await expect(page.locator('[data-testid="cs-interim-ai-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "07-interim-ai-workspace");

    await page.goto(`${STUDIO_SECTION_PATH}/view/proposals`);
    await expect(page.locator('[data-testid="cs-interim-proposals"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "08-interim-proposals");

    await page.goto(`${STUDIO_SECTION_PATH}/view/activity`);
    await expect(page.locator('[data-testid="cs-interim-activity"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "09-interim-activity");

    // Website / culture switching must settle without stale hangs.
    await openStudioSection(page, "content-explorer");
    const website = page.locator('[data-testid="cs-studio-website"]').first();
    await expect(website).toBeVisible({ timeout: 60_000 });
    const optionCount = await website.locator("option").count();
    if (optionCount > 1) {
      const secondLabel = ((await website.locator("option").nth(1).textContent()) ?? "").trim();
      await selectStudioWebsite(page, secondLabel);
    }
    await selectStudioCulture(page, "en-US").catch(() => undefined);
    await expect(page.locator('[data-testid="cs-content-explorer"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "10-explorer-after-context-switch");

    // Knowledge destination must show selected website/culture scope (no silent unscoped profile dump).
    await page.goto(`${STUDIO_SECTION_PATH}/view/knowledge`);
    await expect(page.locator('[data-testid="cs-knowledge-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    const knowledgeScope = page.locator('[data-testid="cs-knowledge-scope-site"]').first();
    if (await knowledgeScope.isVisible().catch(() => false)) {
      await expect(knowledgeScope).not.toHaveText(/^[0-9a-f-]{8,36}$/i);
      await expect(page.locator('[data-testid="cs-knowledge-scope-culture"]').first()).toBeVisible();
      await shot(page, "15-knowledge-scoped");
      if (optionCount > 1) {
        const firstLabel = ((await website.locator("option").nth(0).textContent()) ?? "").trim();
        await selectStudioWebsite(page, firstLabel);
        await expect(page.locator('[data-testid="cs-knowledge-workspace"]').first()).toBeVisible({
          timeout: 60_000,
        });
        await shot(page, "16-knowledge-after-website-switch");
      }
      await selectStudioCulture(page, "en-US").catch(() => undefined);
      await shot(page, "17-knowledge-after-culture-switch");
    }

    // Light / dark
    await openStudioSection(page, "content-explorer");
    await page.emulateMedia({ colorScheme: "dark" });
    await shot(page, "11-explorer-dark");
    await page.emulateMedia({ colorScheme: "light" });

    // Deep link + refresh
    await page.goto(`${STUDIO_SECTION_PATH}/view/health`);
    await page.reload();
    await expect(page.locator('[data-testid="cs-health-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "12-health-deep-link-refresh");

    // Native document workspace views remain (legacy compatibility).
    const documentKey =
      process.env.UMBFY_CI_DOCUMENT_KEY || "c035745c-ca60-4507-9c8a-8a7e7fcb6268";
    await openAiStudio(page, documentKey);
    await shot(page, "13-document-ai-studio");
    await page.goto(
      `/umbraco/section/content/workspace/document/edit/${documentKey}/invariant/view/content-studio-health`,
    );
    await expect(page.locator("umbfy-content-studio-workspace").first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "14-document-health");
  });
});
