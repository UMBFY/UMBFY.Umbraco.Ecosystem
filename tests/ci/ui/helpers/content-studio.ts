import { expect, type Page } from "@playwright/test";

/** Prefer custom elements and visible copy; add data-mark when surfaces expose them. */

export async function openContentStudioDashboard(page: Page): Promise<void> {
  await page.goto("/umbraco/section/content/dashboard/content-studio");
  await expect(page.locator("umbfy-content-studio-dashboard").first()).toBeVisible({ timeout: 60_000 });
  await expect(page.getByText(/Content Studio/i).first()).toBeVisible({ timeout: 30_000 });
}

export async function openAiProviders(page: Page): Promise<void> {
  await page.goto("/umbraco/section/settings/dashboard/content-studio-ai");
  await expect(page.locator("umbfy-content-studio-ai-providers").first()).toBeVisible({ timeout: 60_000 });
  await expect(page.getByText(/AI|provider|connection/i).first()).toBeVisible({ timeout: 30_000 });
}

export async function openMappings(page: Page): Promise<void> {
  await page.goto("/umbraco/section/settings/dashboard/content-studio-mappings");
  await expect(page.locator("umbfy-content-studio-mappings-settings").first()).toBeVisible({ timeout: 60_000 });
  await expect(page.getByText(/mapping|Content Studio/i).first()).toBeVisible({ timeout: 30_000 });
}

export async function openAiStudio(page: Page, documentKey: string): Promise<void> {
  // Umbraco 18 invariant documents use /invariant/view/…; culture variants keep /view/….
  await page.goto(
    `/umbraco/section/content/workspace/document/edit/${documentKey}/invariant/view/content-studio-ai-studio`,
  );
  await expect(page.locator("umbfy-content-studio-ai-studio").first()).toBeVisible({ timeout: 60_000 });
  await expect(page.getByText(/AI Studio|generate|readiness|proposal|Missing prerequisites/i).first()).toBeVisible({
    timeout: 60_000,
  });
}

export async function selectOperation(page: Page, operation: string): Promise<void> {
  const select = page.locator("umbfy-content-studio-ai-studio select, umbfy-content-studio-ai-studio uui-select").first();
  if (await select.count()) {
    await select.selectOption({ value: operation }).catch(async () => {
      await select.click();
      await page.getByText(new RegExp(operation, "i")).first().click();
    });
  }
}

export async function clickGenerate(page: Page): Promise<void> {
  await page.getByRole("button", { name: /generate|submit|run/i }).first().click();
}

export async function waitForJobTerminal(page: Page, timeoutMs = 180_000): Promise<void> {
  await expect(page.getByText(/completed|failed|cancelled|ready for review|proposal/i).first()).toBeVisible({
    timeout: timeoutMs,
  });
}

export async function openProposalReview(page: Page): Promise<void> {
  const open = page.getByRole("button", { name: /open proposal|review/i }).first();
  await expect(open).toBeVisible({ timeout: 60_000 });
  await open.click();
  await expect(page.locator("umbfy-content-studio-proposal-review-modal").first()).toBeVisible({
    timeout: 60_000,
  });
}

export async function acceptVisibleProposalItems(page: Page): Promise<void> {
  const acceptRadios = page.locator(
    "umbfy-content-studio-proposal-review-modal uui-radio[value='accept'], umbfy-content-studio-proposal-review-modal input[type='radio']",
  );
  const radioCount = await acceptRadios.count();
  for (let i = 0; i < Math.min(radioCount, 5); i++) {
    await acceptRadios.nth(i).click().catch(() => undefined);
  }
  const acceptButtons = page.getByRole("button", { name: /^accept$/i });
  const count = await acceptButtons.count();
  for (let i = 0; i < Math.min(count, 5); i++) {
    await acceptButtons.nth(i).click().catch(() => undefined);
  }
  const acceptAll = page.getByRole("button", { name: /accept all/i });
  if (await acceptAll.count()) {
    await acceptAll.first().click().catch(() => undefined);
  }
}

export async function applyToDraft(page: Page): Promise<void> {
  await page.getByRole("button", { name: /apply to draft|apply/i }).first().click();
  const confirm = page.locator("umbfy-content-studio-apply-confirm-modal").first();
  if (await confirm.isVisible().catch(() => false)) {
    await confirm.getByRole("button", { name: /confirm|apply/i }).first().click();
  }
  await expect(page.getByText(/draft|applied|not publish|bookkeeping/i).first()).toBeVisible({
    timeout: 60_000,
  });
}

export async function assertDraftNotPublishedMessaging(page: Page): Promise<void> {
  await expect(page.getByText(/draft/i).first()).toBeVisible({ timeout: 30_000 });
  // Must not claim the document was published by Content Studio.
  const publishedClaim = page.getByText(/published by content studio|auto-published/i);
  await expect(publishedClaim).toHaveCount(0);
}

export async function nativeEditSummary(page: Page, documentKey: string, value: string): Promise<void> {
  await page.goto(`/umbraco/section/content/workspace/document/edit/${documentKey}`);
  const field = page
    .locator(
      '[data-mark="property:summary"] input, [data-mark="property:summary"] textarea, [data-mark*="summary"] input, [data-mark*="summary"] textarea',
    )
    .first();
  await field.waitFor({ state: "visible", timeout: 60_000 });
  await field.fill(value);
  const save = page.getByRole("button", { name: /^save$/i }).first();
  if (await save.isVisible().catch(() => false)) {
    await save.click();
  }
}

export async function revertLastApply(page: Page): Promise<void> {
  const revert = page.getByRole("button", { name: /revert/i }).first();
  await expect(revert).toBeVisible({ timeout: 60_000 });
  await revert.click();
  await expect(page.getByText(/reverted|partial|conflict|already/i).first()).toBeVisible({
    timeout: 60_000,
  });
}

export async function openApplyHistory(page: Page, documentKey?: string): Promise<void> {
  if (documentKey) {
    await openAiStudio(page, documentKey);
  }
  const history = page.getByText(/history|apply history|previous apply/i).first();
  if (await history.isVisible().catch(() => false)) {
    await history.click().catch(() => undefined);
  }
  await expect(page.getByText(/apply|revert|successful|bookkeeping|history/i).first()).toBeVisible({
    timeout: 60_000,
  });
}
