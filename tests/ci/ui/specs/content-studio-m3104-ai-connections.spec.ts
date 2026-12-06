import { test, expect } from "@playwright/test";
import { login } from "../helpers/backoffice";
import {
  expectStudioNavVisible,
  openStudioSection,
  toggleTheme,
} from "../helpers/content-studio-studio";

const SCREEN_DIR = "../../../docs/packages/ContentStudio/media/m3104";

async function shot(page: import("@playwright/test").Page, name: string): Promise<void> {
  await page.screenshot({ path: `${SCREEN_DIR}/${name}.png`, fullPage: true });
}

test.describe("Content Studio M3.10.4 AI connections", () => {
  test.beforeEach(async ({ page }) => {
    test.setTimeout(360_000);
    await login(page);
  });

  test("settings AI dashboard, wizard entry, DP readiness and themes", async ({ page }) => {
    test.setTimeout(420_000);
    await openStudioSection(page, "settings");
    await expectStudioNavVisible(page);
    await expect(page.locator('[data-testid="cs-settings-workspace"]')).toBeVisible({ timeout: 60_000 });

    // AI tab (default).
    await expect(page.locator('[data-testid="cs-ai-connections-dashboard"]')).toBeVisible({ timeout: 60_000 });
    await shot(page, "01-ai-connections-dashboard");

    const empty = page.locator('[data-testid="cs-ai-providers-empty"]');
    const add = page.locator('[data-testid="cs-ai-connection-add"]');
    if (await empty.count()) {
      await expect(empty.first()).toBeVisible();
      await shot(page, "02-no-provider-guidance");
    } else {
      await expect(add.first()).toBeVisible({ timeout: 30_000 });
      await add.first().click();
      await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toBeVisible({ timeout: 30_000 });
      await expect(page.locator('[data-testid="cs-ai-wizard-provider"]')).toBeVisible();
      await shot(page, "02-wizard-provider");

      // Continue to credentials — OpenAI simplified single secret field.
      await page.locator('[data-testid="cs-ai-wizard-next"]').click();
      await expect(page.locator('[data-testid="cs-ai-wizard-credentials"]')).toBeVisible({ timeout: 15_000 });
      await expect(page.locator('[data-testid="cs-ai-wizard-secret"]')).toBeVisible();
      // Endpoint / auth-mode technical fields must not be required for OpenAI.
      await expect(page.getByText(/Uses the official OpenAI API endpoint/i)).toBeVisible();
      await shot(page, "03-wizard-credentials");

      // Cancel without saving secrets into screenshots of filled values.
      await page.getByRole("button", { name: /Cancel/i }).click();
    }

    // Security tab — Data Protection readiness (no attest checkbox).
    await page.getByRole("tab", { name: /Security/i }).click();
    await expect(page.locator('[data-testid="cs-dp-readiness"]')).toBeVisible({ timeout: 30_000 });
    await expect(page.locator('[data-testid="cs-dp-readiness-snippet"]')).toBeVisible();
    await expect(page.getByText(/no checkbox/i)).toBeVisible();
    await shot(page, "04-dp-readiness");

    await toggleTheme(page, "dark");
    await shot(page, "05-ai-settings-dark");
    await toggleTheme(page, "light");

    // Onboarding AI step still links to Settings › AI.
    await openStudioSection(page, "onboarding");
    await expect(page.locator('[data-testid="cs-onboarding"]')).toBeVisible({ timeout: 60_000 });
    await page.locator('[data-testid="cs-onboarding-step-ai-connection"], [data-testid="cs-onboarding-step-ai"]').first().click().catch(async () => {
      await page.getByRole("button", { name: /AI connection/i }).first().click();
    });
    await expect(page.locator('[data-testid="cs-onboarding-panel-ai"]')).toBeVisible({ timeout: 30_000 });
    await expect(page.locator('[data-testid="cs-onboarding-open-ai"]')).toBeVisible();
    await shot(page, "06-onboarding-ai");
  });
});
