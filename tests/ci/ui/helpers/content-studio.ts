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

export async function openAiStudio(page: Page, documentKey: string, culture?: string | null): Promise<void> {
  // Prefer an authorized culture segment when provided; otherwise use invariant for culture-less docs.
  const variant = culture?.trim() ? encodeURIComponent(culture.trim()) : "invariant";
  const candidates = [
    `/umbraco/section/content/workspace/document/edit/${documentKey}/${variant}/view/content-studio-ai-studio`,
  ];
  if (variant !== "invariant") {
    candidates.push(
      `/umbraco/section/content/workspace/document/edit/${documentKey}/invariant/view/content-studio-ai-studio`,
    );
  } else {
    candidates.push(
      `/umbraco/section/content/workspace/document/edit/${documentKey}/en-US/view/content-studio-ai-studio`,
    );
  }

  let opened = false;
  for (const href of candidates) {
    await page.goto(href);
    const studio = page.locator("umbfy-content-studio-ai-studio").first();
    try {
      await expect(studio).toBeVisible({ timeout: 20_000 });
      opened = true;
      break;
    } catch {
      // Try the next supported Umbraco workspace variant.
    }
  }
  if (!opened) {
    await expect(page.locator("umbfy-content-studio-ai-studio").first()).toBeVisible({ timeout: 60_000 });
  }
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
  const modal = page.locator("umbfy-content-studio-proposal-review-modal").first();
  await expect(modal).toBeVisible({ timeout: 60_000 });

  const acceptAll = modal.getByRole("button", { name: /accept all/i }).first();
  if (await acceptAll.isVisible().catch(() => false)) {
    await acceptAll.click();
  } else {
    const acceptRadios = modal.locator("uui-radio[value='accept'], input[type='radio'][value='accept']");
    const radioCount = await acceptRadios.count();
    for (let i = 0; i < Math.min(radioCount, 5); i++) {
      await acceptRadios.nth(i).click({ force: true }).catch(() => undefined);
    }
  }

  const apply = modal.getByRole("button", { name: /apply to draft/i }).first();
  await expect(apply).toBeVisible({ timeout: 30_000 });
  await expect
    .poll(
      async () => {
        const disabled = await apply.getAttribute("disabled");
        const aria = await apply.getAttribute("aria-disabled");
        return disabled === null && aria !== "true";
      },
      { timeout: 90_000 },
    )
    .toBe(true);
}

export async function applyToDraft(page: Page): Promise<void> {
  const modal = page.locator("umbfy-content-studio-proposal-review-modal").first();
  await expect(modal).toBeVisible({ timeout: 60_000 });
  const apply = modal.getByRole("button", { name: /apply to draft/i }).first();
  await expect
    .poll(
      async () => {
        const disabled = await apply.getAttribute("disabled");
        const aria = await apply.getAttribute("aria-disabled");
        return disabled === null && aria !== "true";
      },
      { timeout: 60_000 },
    )
    .toBe(true);
  await apply.click();

  const confirm = page.locator("umbfy-content-studio-apply-confirm-modal").first();
  await expect(confirm).toBeVisible({ timeout: 60_000 });
  await confirm.getByRole("button", { name: /apply to draft|confirm|apply/i }).first().click();

  // Do not match the static "Draft only" warning — wait for the post-apply success/status message.
  await expect(
    modal.getByText(/Draft updated|bookkeeping incomplete|Apply failed|conflict/i).first(),
  ).toBeVisible({ timeout: 90_000 });
  await expect(modal.getByText(/Draft updated|bookkeeping incomplete/i).first()).toBeVisible({
    timeout: 10_000,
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
  const modal = page.locator("umbfy-content-studio-proposal-review-modal").first();
  await expect(modal).toBeVisible({ timeout: 60_000 });
  const revert = modal.getByRole("button", { name: /revert/i }).first();
  await expect
    .poll(
      async () => {
        if (!(await revert.isVisible().catch(() => false))) return false;
        const disabled = await revert.getAttribute("disabled");
        const aria = await revert.getAttribute("aria-disabled");
        return disabled === null && aria !== "true";
      },
      { timeout: 90_000 },
    )
    .toBe(true);
  await revert.click();
  await expect(modal.getByText(/reverted|partial|conflict|already/i).first()).toBeVisible({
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
