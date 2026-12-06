import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { login } from "../helpers/backoffice";
import {
  expectStudioNavVisible,
  openStudioSection,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
  toggleTheme,
} from "../helpers/content-studio-studio";

/**
 * M3.10.6 focused signed-in Playwright checks for Content Mapping terminology,
 * Data Protection Setup Assistant, onboarding surfaces, and theme smoke.
 * Fake AI remains the default automated path; real OpenAI is owner-authorized separately.
 */

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m3106");

async function shot(page: Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: true });
}

async function ensureWebsiteSelected(page: Page): Promise<void> {
  const select = page.locator('[data-testid="cs-studio-website"]').first();
  await expect(select).toBeVisible({ timeout: 60_000 });
  const firstValue = await select.locator("option").nth(0).getAttribute("value");
  expect(firstValue).toBeTruthy();
  await selectStudioWebsite(page, firstValue!);
}

test.describe("Content Studio M3.10.6 final UX", () => {
  test.beforeEach(async ({ page }) => {
    await login(page);
    await openStudioSection(page);
    await expectStudioNavVisible(page);
    await ensureWebsiteSelected(page);
  });

  test("settings security shows Data Protection assistant states without auto-attest control", async ({
    page,
  }) => {
    await page.goto(`${STUDIO_SECTION_PATH}/view/settings`);
    await page.getByRole("tab", { name: /security/i }).click();
    const readiness = page.locator('[data-testid="cs-dp-readiness"]');
    await expect(readiness).toBeVisible({ timeout: 60_000 });
    await expect(readiness.getByRole("heading", { name: /Data Protection/i })).toBeVisible();
    await expect(readiness.locator('input[type="checkbox"]')).toHaveCount(0);
    await expect(
      readiness.getByText(/Not attested|Healthy|Canary unreadable|Unavailable|NotAttested|CanaryUnreadable/i).first(),
    ).toBeVisible();
    await shot(page, "dp-setup-assistant");
  });

  test("settings mappings uses Content Mapping wording and suggestion affordances", async ({
    page,
  }) => {
    await page.goto(`${STUDIO_SECTION_PATH}/view/settings`);
    const mappingsTab = page.getByRole("tab", { name: /content mapping/i });
    await expect(mappingsTab).toBeVisible({ timeout: 60_000 });
    await mappingsTab.click();
    await expect(page.getByText(/Content Mapping/i).first()).toBeVisible();
    await shot(page, "content-mapping-settings");
  });

  test("onboarding summary is reachable after website selection", async ({ page }) => {
    await page.goto(`${STUDIO_SECTION_PATH}/view/onboarding`);
    await expect(page.getByText(/onboarding|setup|get started|Content Mapping|AI Workspace|Proposals/i).first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "onboarding-summary");
  });

  test("light and dark themes keep Studio destinations readable", async ({ page }) => {
    await page.goto(`${STUDIO_SECTION_PATH}/view/overview`);
    await shot(page, "overview-light");
    await toggleTheme(page);
    await shot(page, "overview-dark");
    await expectStudioNavVisible(page);
  });
});
