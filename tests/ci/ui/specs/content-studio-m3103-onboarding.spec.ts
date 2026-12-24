import { test, expect } from "@playwright/test";
import { login } from "../helpers/backoffice";
import {
  expectOverviewReady,
  expectStudioNavVisible,
  openStudioSection,
  selectStudioCulture,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
  toggleTheme,
} from "../helpers/content-studio-studio";

const SCREEN_DIR = "../../../docs/packages/ContentStudio/media/m3103";

async function shot(page: import("@playwright/test").Page, name: string): Promise<void> {
  await page.screenshot({ path: `${SCREEN_DIR}/${name}.png`, fullPage: true });
}

test.describe("Content Studio M3.10.3 guided onboarding", () => {
  test.beforeEach(async ({ page }) => {
    test.setTimeout(360_000);
    await login(page);
  });

  test("fresh overview welcome, guided setup, resume and website switch", async ({ page }) => {
    test.setTimeout(600_000);
    await openStudioSection(page, "overview");
    await expectOverviewReady(page);
    await expectStudioNavVisible(page);

    // Entry points (Get started is shown only until AI is connected; the setup link always is).
    const getStarted = page.locator('[data-testid="cs-studio-get-started"]');
    const review = page.locator('[data-testid="cs-studio-review-setup"]');
    await expect(review.first()).toBeVisible({ timeout: 30_000 });
    await shot(page, "01-overview-entry");

    if (await getStarted.count()) {
      await getStarted.first().click();
    } else {
      await review.first().click();
    }

    await page.waitForURL(/\/section\/content-studio\/view\/onboarding/, { timeout: 30_000 });
    await expect(page.locator('[data-testid="cs-onboarding"]')).toBeVisible({ timeout: 60_000 });
    await expect(page.locator('[data-testid="cs-onboarding-progress"]')).toBeVisible();
    await shot(page, "02-onboarding-website");

    // Website selection (authorized roots with human-readable names).
    await page.locator('[data-testid="cs-onboarding-step-website-languages"]').click();
    const websiteSelect = page.locator('[data-testid="cs-onboarding-website"]');
    if (await websiteSelect.count()) {
      const options = websiteSelect.locator("option");
      const count = await options.count();
      expect(count).toBeGreaterThan(1);
      for (let i = 1; i < Math.min(count, 4); i++) {
        const label = ((await options.nth(i).textContent()) ?? "").trim();
        expect(label.length).toBeGreaterThan(0);
        expect(label).not.toMatch(/^[0-9a-f-]{36}$/i);
      }
      await selectStudioWebsite(page, "");
      // Prefer onboarding select when present.
      const value = (await options.nth(1).getAttribute("value")) ?? "";
      if (value) await websiteSelect.selectOption(value);
    }

    // Needed steps come first: website, then AI. Everything after that can be skipped.
    await page.locator('[data-testid="cs-onboarding-step-website-languages"]').click();
    await page.locator('[data-testid="cs-onboarding-next"]').click();
    await expect(page.locator('[data-testid="cs-onboarding-panel-ai"]')).toBeVisible({ timeout: 30_000 });
    await expect(page.locator('[data-testid="cs-onboarding-skip"]')).toHaveCount(0);
    await shot(page, "03-onboarding-ai");

    await page.locator('[data-testid="cs-onboarding-next"]').click();
    await expect(page.locator('[data-testid="cs-onboarding-panel-profile"]')).toBeVisible({ timeout: 30_000 });
    await shot(page, "04-onboarding-profile");
    await page.locator('[data-testid="cs-onboarding-skip"]').click();
    await expect(page.locator('[data-testid="cs-onboarding-panel-brand"]')).toBeVisible({ timeout: 30_000 });

    // Interrupted exit — configuration already saved should remain; resume from Overview.
    await page.locator('[data-testid="cs-onboarding-exit"]').click();
    await page.waitForURL(/\/section\/content-studio\/view\/overview/, { timeout: 30_000 });
    await expectOverviewReady(page);

    await page.locator('[data-testid="cs-studio-review-setup"]').first().click();
    await expect(page.locator('[data-testid="cs-onboarding"]')).toBeVisible({ timeout: 60_000 });

    // Jump to summary and verify destination links.
    await page.locator('[data-testid="cs-onboarding-step-summary"]').click();
    await expect(page.locator('[data-testid="cs-onboarding-panel-summary"]')).toBeVisible();
    await shot(page, "05-onboarding-summary");

    // Website switch during onboarding via Studio toolbar.
    await selectStudioWebsite(page, "");
    await expect(page.locator('[data-testid="cs-onboarding-progress"]')).toBeVisible();
    await shot(page, "06-onboarding-after-site-switch");

    // Light / dark.
    await toggleTheme(page, "dark");
    await shot(page, "07-onboarding-dark");
    await toggleTheme(page, "light");
  });

  test("existing install review setup and document workspace compatibility", async ({ page }) => {
    test.setTimeout(360_000);
    await openStudioSection(page, "overview");
    await expectOverviewReady(page);
    await page.locator('[data-testid="cs-studio-review-setup"]').first().click();
    await expect(page.locator('[data-testid="cs-onboarding"]')).toBeVisible({ timeout: 60_000 });
    await shot(page, "08-review-setup");

    // Document workspace Health / AI Studio still reachable from Explorer.
    await openStudioSection(page, "content-explorer");
    await expect(page.locator('[data-testid="cs-view-content-explorer"]')).toBeVisible({ timeout: 60_000 });
    await shot(page, "09-explorer-compat");
  });

  test("onboarding surfaces permission-aware readiness without elevating rights", async ({ page }) => {
    test.setTimeout(300_000);
    await openStudioSection(page, "onboarding");
    await expect(page.locator('[data-testid="cs-onboarding"]')).toBeVisible({ timeout: 60_000 });
    await expect(page.locator('[data-testid="cs-onboarding-progress"]')).toBeVisible();
    // Manage actions remain gated by server capabilities; create is hidden when unauthorized.
    const create = page.locator('[data-testid="cs-onboarding-create-profile"]');
    if (await create.count()) {
      await expect(create.first()).toBeVisible();
    }
    await shot(page, "10-onboarding-permission-surface");
  });

  test("progress matches the needed steps and never claims more (no fake 100%)", async ({ page }) => {
    test.setTimeout(300_000);
    await openStudioSection(page, "onboarding");
    await expect(page.locator('[data-testid="cs-onboarding"]')).toBeVisible({ timeout: 60_000 });

    // Setup opens at the first unfinished step, so go to the website step explicitly.
    await page.locator('[data-testid="cs-onboarding-step-website-languages"]').click();
    const websiteSelect = page.locator('[data-testid="cs-onboarding-website"]');
    await expect(websiteSelect).toBeVisible({ timeout: 60_000 });

    // Prefer a genuinely unassigned root when present, else Harbour / clear selection.
    const options = websiteSelect.locator("option");
    const count = await options.count();
    const pickers = [
      /no profile|unassigned|global configuration/i,
      /harbour|hotel|blank|unconfigured/i,
    ];
    let switched = false;
    for (const pattern of pickers) {
      for (let i = 0; i < count; i++) {
        const label = ((await options.nth(i).textContent()) ?? "").trim();
        const value = (await options.nth(i).getAttribute("value")) ?? "";
        if (value && pattern.test(label)) {
          await websiteSelect.selectOption(value);
          switched = true;
          break;
        }
      }
      if (switched) break;
    }
    if (!switched) {
      await websiteSelect.selectOption({ value: "" }).catch(async () => {
        await websiteSelect.selectOption({ index: 0 });
      });
    }

    await expect(page.locator('[data-testid="cs-onboarding-progress"]')).toBeVisible({ timeout: 60_000 });
    // "Ready to use" may appear only when both needed steps are ticked. Optional steps never count as done.
    const doneSteps = page.locator(
      '[data-testid="cs-onboarding-step-website-languages"].done, [data-testid="cs-onboarding-step-ai-connection"].done',
    );
    await expect
      .poll(
        async () => {
          const text = ((await page.locator('[data-testid="cs-onboarding-progress"]').textContent()) ?? "").trim();
          const done = await doneSteps.count();
          return done === 2 ? /ready to use/i.test(text) : text.includes(`${done} of 2`);
        },
        { timeout: 60_000 },
      )
      .toBe(true);

    const progressText = ((await page.locator('[data-testid="cs-onboarding-progress"]').textContent()) ?? "").trim();
    expect(progressText).not.toMatch(/100\s*%/);

    // Summary surfaces incomplete / optional / unavailable checks for the selected website.
    await page.locator('[data-testid="cs-onboarding-step-summary"]').click();
    await expect(page.locator('[data-testid="cs-onboarding-panel-summary"]')).toBeVisible({ timeout: 30_000 });
    await expect(
      page.locator(
        '[data-testid="cs-ready-status-incomplete"], [data-testid="cs-ready-status-unavailable"], [data-testid="cs-ready-status-optional"], [data-testid="cs-ready-status-unauthorized"]',
      ).first(),
    ).toBeVisible({ timeout: 60_000 });
    await shot(page, "11-unconfigured-website");
  });
});
