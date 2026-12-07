import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import {
  assertLoadedPackageVersion,
  ensureTransmissionConsent,
  ensureWebsiteSelected,
  managementGet,
  readDocumentJson,
  readPublishedDocumentJson,
  STUDIO_SECTION_PATH,
} from "../helpers/content-studio-journey";
import { login } from "../helpers/backoffice";

/**
 * M4.2 Page Composer — mandatory signed-in Playwright acceptance.
 * Requires a running host with Content Studio 0.4.1 and the PilotFakeAiProvider.
 * No conditional skips for mandatory fixtures or journey steps.
 * Plans only: never creates or modifies Umbraco content documents.
 */

const EXPECTED_PACKAGE_VERSION = "0.4.1";

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m42");

async function shot(page: Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: false });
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

/** Native Umbraco tree picker: expand Content, select preferred website root, confirm Choose. */
async function pickAuthorizedParent(page: Page): Promise<string> {
  const pickBtn = page.locator('[data-testid="cs-page-composer-pick-document"]').first();
  await expect(pickBtn).toBeVisible();
  await pickBtn.click();

  const chooseBtn = page.locator("uui-button[label='Choose']").first();
  await expect(chooseBtn).toBeAttached({ timeout: 30_000 });
  await page.waitForTimeout(500);

  const preferredHint = (process.env.UMBFY_CI_SITE_HINT || "Harbour").trim();
  const preferredNode = page
    .locator("umb-tree-picker-modal, uui-modal-sidebar")
    .getByText(new RegExp(preferredHint.replace(/[.*+?^${}()|[\]\\]/g, "\\$&"), "i"))
    .first();

  for (let attempt = 0; attempt < 8 && (await preferredNode.count()) === 0; attempt++) {
    const expands = page.locator(
      "umb-tree-picker-modal uui-symbol-expand, uui-modal-sidebar uui-symbol-expand",
    );
    const expandCount = await expands.count();
    if (expandCount > 0) {
      await expands.nth(Math.min(attempt, expandCount - 1)).click({ force: true });
    }
    await page.waitForTimeout(700);
  }

  await expect(preferredNode, "Authorized parent must appear in the document picker").toBeVisible({
    timeout: 30_000,
  });
  await preferredNode.click({ force: true });
  await page.waitForTimeout(300);

  await chooseBtn.click({ force: true });
  await expect(chooseBtn).toBeHidden({ timeout: 15_000 }).catch(async () => {
    await page.locator("umb-backoffice-modal-container umb-tree-picker-modal").waitFor({
      state: "detached",
      timeout: 15_000,
    });
  });

  const documentLabel = page.locator('[data-testid="cs-page-composer-document-key"]').first();
  await expect(documentLabel).not.toHaveText("—", { timeout: 30_000 });
  const parentLabel = (await documentLabel.textContent())?.trim() ?? "";
  expect(parentLabel.length).toBeGreaterThan(0);
  expect(parentLabel).not.toMatch(/^Document [0-9a-f]{8}/i);
  return parentLabel;
}

async function fillUuiField(page: Page, testId: string, value: string): Promise<void> {
  const host = page.locator(`[data-testid="${testId}"]`).first();
  await expect(host).toBeVisible({ timeout: 30_000 });
  // uui-input / uui-textarea keep state on the host; Lit @input reads e.target.value from the host.
  await host.evaluate((el, next) => {
    const target = el as HTMLElement & { value: string };
    target.value = next;
    el.dispatchEvent(new Event("input", { bubbles: true }));
    el.dispatchEvent(new Event("change", { bubbles: true }));
  }, value);
  const inner = host.locator("textarea, input").first();
  if ((await inner.count()) > 0) {
    await inner.fill(value);
    await host.evaluate((el, next) => {
      (el as HTMLElement & { value: string }).value = next;
      el.dispatchEvent(new Event("input", { bubbles: true }));
    }, value);
  }
}

/** The disposable fixture is deliberately bounded; never silently truncate the child snapshot. */
async function snapshotDirectChildren(page: Page, parentKey: string) {
  const ids: string[] = [];
  let total = 0;
  for (let skip = 0; ; skip += 100) {
    const response = await managementGet(page,
      `/umbraco/management/api/v1/tree/document/children?parentId=${encodeURIComponent(parentKey)}&skip=${skip}&take=100`);
    expect(response.status, response.text).toBe(200);
    const data = response.json as { total: number; items: Array<{ id: string }> };
    expect(Array.isArray(data.items)).toBe(true);
    expect(Number.isInteger(data.total)).toBe(true);
    total = data.total;
    expect(total, "Child snapshot fixture must be bounded").toBeLessThanOrEqual(1000);
    ids.push(...data.items.map((item) => item.id));
    if (ids.length >= total) break;
    expect(data.items.length).toBe(100);
  }
  expect(ids.length).toBe(total);
  expect(new Set(ids).size).toBe(total);
  return Promise.all(ids.sort().map(async (id) => ({
    id,
    draft: await readDocumentJson(page, id),
    published: await readPublishedDocumentJson(page, id),
  })));
}

async function confirmEstimateIfRequired(page: Page): Promise<void> {
  const estimateBox = page.locator('[data-testid="cs-page-composer-estimate"]').first();
  const confirmBtn = page.locator('[data-testid="cs-page-composer-confirm-estimate"]').first();
  const plan = page.locator('[data-testid="cs-page-composer-plan"]').first();
  const error = page.locator('[data-testid="cs-page-composer-error"]').first();

  // Product gate: confirmation UI appears when estimate ≥ 2000 tokens; otherwise job starts immediately.
  await expect
    .poll(
      async () => {
        if (await estimateBox.isVisible().catch(() => false)) return "estimate";
        if (await plan.isVisible().catch(() => false)) return "plan";
        if (await error.isVisible().catch(() => false)) return "error";
        return "wait";
      },
      { timeout: 60_000 },
    )
    .not.toBe("wait");

  if (await estimateBox.isVisible().catch(() => false)) {
    await expect(estimateBox).toContainText(/token/i);
    await expect(confirmBtn).toBeVisible();
    await confirmBtn.click();
  }
}

test.describe("Content Studio M4.2 Page Planning", () => {
  test.beforeEach(async ({ page }) => {
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    const siteRootKey = await ensureWebsiteSelected(page);
    await ensureTransmissionConsent(page, siteRootKey);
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

    await expect(page.locator('[data-testid="cs-page-composer"]')).not.toContainText(/publish/i);
    await expect(page.locator('[data-testid="cs-page-composer"]')).not.toContainText(/create page/i);

    const improveRadio = page.locator('uui-radio[value="improve-existing"]').first();
    await expect(improveRadio).toBeVisible();
    await expect(improveRadio).toHaveAttribute("disabled", "");

    await shot(page, "m42-page-composer-mounted");
  });

  test("Full plan cycle: parent, estimate, generate, edit, approve — no content writes", async ({ page }) => {
    await navigateToComposer(page);

    // 1. Pick authorized parent via native picker (mandatory).
    const parentLabel = await pickAuthorizedParent(page);
    const documentLabel = page.locator('[data-testid="cs-page-composer-document-key"]').first();

    // 2. Document type and composition property must be selected (uui-select exposes .value).
    const docTypeSelect = page.locator('[data-testid="cs-page-composer-doctype"]').first();
    await expect(docTypeSelect).toBeVisible();
    await expect
      .poll(async () =>
        docTypeSelect.evaluate((el) => String((el as HTMLSelectElement).value || "").trim()).catch(() => ""),
      )
      .not.toBe("");

    const propertySelect = page.locator('[data-testid="cs-page-composer-property"]').first();
    if (await propertySelect.isVisible().catch(() => false)) {
      await expect
        .poll(async () =>
          propertySelect.evaluate((el) => String((el as HTMLSelectElement).value || "").trim()).catch(() => ""),
        )
        .not.toBe("");
    }

    // Capture content state before the workflow (authority = selected parent label is non-GUID name).
    const beforeState = parentLabel;

    // 3. Name / brief / objective / audience.
    const pageName = "Named services page";
    await fillUuiField(page, "cs-page-composer-page-name", pageName);
    await fillUuiField(
      page,
      "cs-page-composer-brief",
      "Create a services overview page with hero, features and call-to-action sections.",
    );
    await fillUuiField(page, "cs-page-composer-objective", "Explain consulting services clearly.");
    await fillUuiField(page, "cs-page-composer-audience", "Small business owners");

    // 4. Enable approved Business Intelligence.
    const biCheckbox = page.locator('[data-testid="cs-page-composer-business-context"]').first();
    await expect(biCheckbox).toBeVisible();
    await biCheckbox.click({ force: true });

    // 5. Generate — the BI estimate must require confirmation. Capture its real target
    // and verify draft/published state using the Management API before provider execution.
    const estimateRequest = page.waitForRequest((r) => r.method() === "POST" && r.url().endsWith("/page-plans/estimate"));
    await page.locator('[data-testid="cs-page-composer-generate"]').first().click({ force: true });
    const estimatePayload = (await estimateRequest).postDataJSON() as { pageName: string; parentDocumentKey: string; includeBusinessContext: boolean };
    expect(estimatePayload.pageName).toBe(pageName);
    expect(estimatePayload.includeBusinessContext).toBe(true);
    expect(estimatePayload.parentDocumentKey).toMatch(/^[0-9a-f-]{36}$/i);
    const parentKey = estimatePayload.parentDocumentKey;
    await expect(page.locator('[data-testid="cs-page-composer-estimate"]')).toBeVisible({ timeout: 60_000 });
    const draftBefore = await readDocumentJson(page, parentKey);
    const publishedBefore = await readPublishedDocumentJson(page, parentKey);
    const childrenBefore = await snapshotDirectChildren(page, parentKey);
    expect(publishedBefore, "A published parent fixture is mandatory").not.toBeNull();
    const proposalResponse = page.waitForResponse((r) => r.request().method() === "GET" && /\/page-plans\/[0-9a-f-]{36}$/i.test(r.url()) && r.status() === 200);
    await page.locator('[data-testid="cs-page-composer-confirm-estimate"]').first().click();
    const proposalUrl = new URL((await proposalResponse).url()).pathname;

    // 6. Job reaches successful terminal state with a plan.
    await expect(page.locator('[data-testid="cs-page-composer-plan"]').first()).toBeVisible({
      timeout: 180_000,
    });
    await expect(page.locator('[data-testid="cs-page-composer-error"]')).toHaveCount(0);

    const sections = page.locator(
      '[data-testid="cs-page-composer-sections"] [data-testid^="cs-page-composer-section-"]:not([data-testid$="-up"]):not([data-testid$="-down"]):not([data-testid$="-remove"])',
    );
    await expect.poll(async () => sections.count()).toBeGreaterThan(0);
    await shot(page, "m42-plan-generated");

    const lifecycle = page.locator('[data-testid="cs-page-composer-plan"]').first();
    await expect(lifecycle).toContainText(/ready-for-review|requires-input/i);
    await expect(page.locator('[data-testid="cs-page-composer-no-write"]')).toBeVisible();

    // 7. Read the persisted plan, then verify an actual edit and revision increment.
    type StoredPlan = { proposalRevision: number; plan: { pageName: string; lifecycleState: string; sections: Array<{ clientTempId: string; sortOrder: number }> } };
    const readPlan = async (): Promise<StoredPlan> => {
      const response = await managementGet(page, proposalUrl);
      expect(response.status, response.text).toBe(200);
      return response.json as StoredPlan;
    };
    const original = await readPlan();
    expect(original.plan.pageName).toBe(pageName);
    expect(original.plan.sections.length).toBeGreaterThan(1);
    const order = (p: StoredPlan) => [...p.plan.sections].sort((a, b) => a.sortOrder - b.sortOrder).map((s) => s.clientTempId);
    const expectedOrder = order(original);
    [expectedOrder[0], expectedOrder[1]] = [expectedOrder[1]!, expectedOrder[0]!];
    const moveDown = sections.first().locator('[data-testid="cs-page-composer-section-down"]').first();
    await expect(moveDown).toBeEnabled();
    await moveDown.click();
    await expect.poll(async () => (await readPlan()).proposalRevision).toBe(original.proposalRevision + 1);
    expect(order(await readPlan())).toEqual(expectedOrder);

    // 8. Approve and confirm via reload of the plan surface.
    const approveBtn = page.locator('[data-testid="cs-page-composer-approve"]').first();
    await expect(approveBtn).toBeEnabled({ timeout: 30_000 });
    await approveBtn.click();
    await expect(lifecycle).toContainText(/approved/i, { timeout: 30_000 });
    await shot(page, "m42-plan-approved");

    // 9. Independently reload approval and compare actual parent draft and published state.
    const approved = await readPlan();
    expect(approved.plan.lifecycleState).toBe("approved");
    expect(approved.proposalRevision).toBe(original.proposalRevision + 2);
    expect(order(approved)).toEqual(expectedOrder);
    expect(await readDocumentJson(page, parentKey)).toEqual(draftBefore);
    expect(await readPublishedDocumentJson(page, parentKey)).toEqual(publishedBefore);
    expect(await snapshotDirectChildren(page, parentKey)).toEqual(childrenBefore);
    expect(await documentLabel.textContent()).toContain(beforeState);

    await shot(page, "m42-full-cycle-complete");
  });

  test("Business-context-disabled generation succeeds", async ({ page }) => {
    await navigateToComposer(page);

    await pickAuthorizedParent(page);

    await fillUuiField(page, "cs-page-composer-brief", "Short overview page without business context.");

    const biCheckbox = page.locator('[data-testid="cs-page-composer-business-context"]').first();
    const checked = await biCheckbox.evaluate((el: HTMLInputElement) => el.checked);
    if (checked) await biCheckbox.click({ force: true });

    await page.locator('[data-testid="cs-page-composer-generate"]').first().click({ force: true });
    await confirmEstimateIfRequired(page);

    await expect(page.locator('[data-testid="cs-page-composer-plan"]').first()).toBeVisible({
      timeout: 180_000,
    });
    await expect(page.locator('[data-testid="cs-page-composer-error"]')).toHaveCount(0);
    await shot(page, "m42-bi-disabled-generation");
  });

  test("Improve-existing intent is disabled with deferred message", async ({ page }) => {
    await navigateToComposer(page);

    await expect(page.locator('[data-testid="cs-page-composer-improve-deferred"]')).toBeVisible();
    await expect(page.locator('[data-testid="cs-page-composer-improve-deferred"]')).toContainText(/deferred/i);
    await shot(page, "m42-improve-deferred");
  });

  test("Website/culture change clears a previously generated plan", async ({ page }) => {
    await navigateToComposer(page);

    // Generate a plan first so scope-change has something to clear.
    await pickAuthorizedParent(page);
    await fillUuiField(page, "cs-page-composer-brief", "Scope-change plan seed.");
    await page.locator('[data-testid="cs-page-composer-generate"]').first().click({ force: true });
    await confirmEstimateIfRequired(page);
    await expect(page.locator('[data-testid="cs-page-composer-plan"]').first()).toBeVisible({
      timeout: 180_000,
    });

    const cultureSelect = page.locator('[data-testid="cs-studio-culture"]').first();
    await expect(cultureSelect).toBeVisible({ timeout: 30_000 });
    const options = cultureSelect.locator("option");
    const optionCount = await options.count();
    expect(optionCount, "At least two cultures required for scope-change acceptance").toBeGreaterThan(1);
    const currentCulture = await cultureSelect.inputValue();
    const nextCulture = await options.evaluateAll((elements, current) =>
      elements.map((element) => (element as HTMLOptionElement).value)
        .find((value) => value && value !== current), currentCulture);
    expect(nextCulture, "A different authorized culture is required").toBeTruthy();

    // Hold a real approval response while scope changes. The old plan must never
    // be restored, even if a transport delivers the already-completed response late.
    let release!: () => void;
    const hold = new Promise<void>((resolve) => { release = resolve; });
    let approvalFetched!: () => void;
    const fetched = new Promise<void>((resolve) => { approvalFetched = resolve; });
    const approveRoute = "**/page-plans/*/approve?*";
    await page.route(approveRoute, async (route) => {
      const response = await route.fetch();
      approvalFetched();
      await hold;
      await route.fulfill({ response }).catch(() => undefined);
    });
    try {
      const approve = page.locator('[data-testid="cs-page-composer-approve"]').first();
      await expect(approve).toBeEnabled();
      await approve.click();
      await fetched;
      await cultureSelect.selectOption(nextCulture!);
      await expect(page.locator('[data-testid="cs-page-composer-plan"]')).toHaveCount(0);
    } finally {
      release();
      await page.unroute(approveRoute);
    }

    await expect(page.locator('[data-testid="cs-page-composer-plan"]')).toHaveCount(0, {
      timeout: 30_000,
    });
    await shot(page, "m42-scope-change");
  });
});
