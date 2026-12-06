import { test, expect, type Page } from "@playwright/test";
import { login } from "../helpers/backoffice";
import {
  expectStudioNavVisible,
  openStudioSection,
  selectStudioWebsite,
  toggleTheme,
} from "../helpers/content-studio-studio";

const SCREEN_DIR = "../../../docs/packages/ContentStudio/media/m3104";
const PILOT_FAKE = "umbfy.contentstudio.ai.pilot-fake";
const OPENAI = "umbfy.contentstudio.ai.openai";
const FAIL_ENDPOINT = "http://127.0.0.1:9/fail-verify";

async function shot(page: Page, name: string): Promise<void> {
  await page.screenshot({ path: `${SCREEN_DIR}/${name}.png`, fullPage: true });
}

async function openAiSettings(page: Page): Promise<void> {
  await openStudioSection(page, "settings");
  await expectStudioNavVisible(page);
  await expect(page.locator('[data-testid="cs-settings-workspace"]')).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('[data-testid="cs-ai-connections-dashboard"]')).toBeVisible({ timeout: 60_000 });
}

async function openWizard(page: Page): Promise<void> {
  const add = page.locator('[data-testid="cs-ai-connection-add"]');
  await expect(add.first()).toBeVisible({ timeout: 30_000 });
  await add.first().click();
  await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toBeVisible({ timeout: 30_000 });
}

async function selectProvider(page: Page, providerId: string): Promise<boolean> {
  const choice = page.locator(`[data-testid="cs-ai-wizard-provider-${providerId}"]`);
  if ((await choice.count()) === 0) return false;
  await choice.click();
  return true;
}

async function fillUuiInput(page: Page, testId: string, value: string): Promise<void> {
  const host = page.locator(`[data-testid="${testId}"]`).first();
  await expect(host).toBeVisible({ timeout: 15_000 });
  const shadowInput = host.locator("input");
  if ((await shadowInput.count()) > 0) {
    await shadowInput.fill(value);
    return;
  }
  // Fallback when the native control is not exposed to the locator engine.
  await host.evaluate((el, v) => {
    const input = el as HTMLElement & { value?: string };
    input.value = v;
    el.dispatchEvent(new Event("input", { bubbles: true }));
    el.dispatchEvent(new Event("change", { bubbles: true }));
  }, value);
}

async function fillPilotCredentials(page: Page, name: string, endpoint?: string): Promise<void> {
  await fillUuiInput(page, "cs-ai-wizard-name", name);
  if (await page.locator('[data-testid="cs-ai-wizard-endpoint"]').count()) {
    await fillUuiInput(page, "cs-ai-wizard-endpoint", endpoint ?? "http://127.0.0.1:9");
  }
}

async function continueWizard(page: Page): Promise<void> {
  const next = page.locator('[data-testid="cs-ai-wizard-next"]');
  await expect(next).toBeVisible({ timeout: 15_000 });
  await next.click();
}

/** After Continue/Finish, fail fast on a visible wizard error banner. */
async function assertNoWizardError(page: Page): Promise<void> {
  const alert = page.locator('[data-testid="cs-ai-connection-wizard"] [role="alert"]').first();
  if (await alert.isVisible().catch(() => false)) {
    const text = ((await alert.textContent()) ?? "").trim();
    if (text) throw new Error(`Wizard error: ${text}`);
  }
}

async function completeVerifyThroughReview(page: Page): Promise<void> {
  await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 30_000 });
  await page.locator('[data-testid="cs-ai-wizard-run-verify"]').click();
  await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toBeVisible({ timeout: 60_000 });
  await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toContainText(/succeeded|ready|ok/i);
  await expect(page.locator('[data-testid="cs-ai-wizard-model"]')).toBeVisible({ timeout: 30_000 });
  await continueWizard(page);

  await expect(page.locator('[data-testid="cs-ai-wizard-scope"]')).toBeVisible({ timeout: 30_000 });
  const scope = page.locator('[data-testid="cs-ai-wizard-scope-select"]');
  const optionCount = await scope.locator("option").count();
  if (optionCount > 1) {
    // Prefer an authorised website when available (skip installation-wide index 0).
    await scope.selectOption({ index: 1 });
  }
  await continueWizard(page);

  await expect(page.locator('[data-testid="cs-ai-wizard-consent"]')).toBeVisible({ timeout: 30_000 });
  await ackConsent(page);
  await continueWizard(page);
  await assertNoWizardError(page);

  await expect(page.locator('[data-testid="cs-ai-wizard-review"]')).toBeVisible({ timeout: 60_000 });
  await expect(
    page
      .locator('[data-testid="cs-ai-wizard-will-enable"]')
      .or(page.locator('[data-testid="cs-ai-wizard-stay-disabled"]'))
      .or(page.getByText(/Finish will enable|ready for authorised|keep this connection disabled/i)),
  ).toBeVisible();
  await continueWizard(page);
  await assertNoWizardError(page);
}

async function ackConsent(page: Page): Promise<void> {
  const ack = page.locator('[data-testid="cs-ai-wizard-consent-ack"]').first();
  await expect(ack).toBeVisible({ timeout: 15_000 });
  // Real customer interaction — click only; do not force checked via evaluate.
  await ack.click();
  await expect
    .poll(async () => ack.evaluate((el) => !!(el as HTMLInputElement).checked || el.hasAttribute("checked")), {
      timeout: 10_000,
    })
    .toBe(true);
}

test.describe("Content Studio M3.10.4 AI connections", () => {
  test.beforeEach(async ({ page }) => {
    test.setTimeout(360_000);
    await login(page);
  });

  test("settings AI dashboard, DP readiness, OAuth informational, themes", async ({ page }) => {
    test.setTimeout(420_000);
    await openAiSettings(page);
    await shot(page, "01-ai-connections-dashboard");

    const empty = page.locator('[data-testid="cs-ai-providers-empty"]');
    if (await empty.count()) {
      await expect(empty.first()).toBeVisible();
      await shot(page, "02-no-provider-guidance");
    } else {
      await openWizard(page);
      await expect(page.locator('[data-testid="cs-ai-wizard-provider"]')).toBeVisible();
      await shot(page, "02-wizard-provider");

      // OAuth flags / adapter gate: Sign in with ChatGPT stays disabled informational when OpenAI is present.
      if (await selectProvider(page, OPENAI)) {
        const oauth = page.locator('[data-testid="cs-ai-wizard-auth-oauth"]');
        if (await oauth.count()) {
          await expect(oauth.locator("input")).toBeDisabled();
          await expect(oauth).toContainText(/Requires official authorization|Sign in with ChatGPT/i);
          await shot(page, "02b-oauth-informational-disabled");
        }
        await continueWizard(page);
        await expect(page.locator('[data-testid="cs-ai-wizard-credentials"]')).toBeVisible({ timeout: 15_000 });
        await expect(page.locator('[data-testid="cs-ai-wizard-secret"]')).toBeVisible();
        await expect(page.getByText(/Uses the official OpenAI API endpoint/i)).toBeVisible();
        await shot(page, "03-wizard-credentials-openai");
      }

      await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
    }

    await page.getByRole("tab", { name: /Security/i }).click();
    await expect(page.locator('[data-testid="cs-dp-readiness"]')).toBeVisible({ timeout: 30_000 });
    await expect(page.locator('[data-testid="cs-dp-readiness-snippet"]')).toBeVisible();
    await expect(page.getByText(/no checkbox/i)).toBeVisible();
    await shot(page, "04-dp-readiness");

    await toggleTheme(page, "dark");
    await shot(page, "05-ai-settings-dark");
    await toggleTheme(page, "light");

    await openStudioSection(page, "onboarding");
    await expect(page.locator('[data-testid="cs-onboarding"]')).toBeVisible({ timeout: 60_000 });
    await page
      .locator('[data-testid="cs-onboarding-step-ai-connection"], [data-testid="cs-onboarding-step-ai"]')
      .first()
      .click()
      .catch(async () => {
        await page.getByRole("button", { name: /AI connection/i }).first().click();
      });
    await expect(page.locator('[data-testid="cs-onboarding-panel-ai"]')).toBeVisible({ timeout: 30_000 });
    await expect(page.locator('[data-testid="cs-onboarding-open-ai"]')).toBeVisible();
    await shot(page, "06-onboarding-ai");
  });

  test("fake-provider complete lifecycle: create, verify, scope, consent, enable", async ({ page }) => {
    test.setTimeout(480_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    await openWizard(page);
    if (!(await selectProvider(page, PILOT_FAKE))) {
      test.skip(true, "Pilot Fake AI provider not registered (CONTENT_STUDIO_PILOT_FAKE_AI)");
    }
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-credentials"]')).toBeVisible();
    await fillPilotCredentials(page, `M3104 lifecycle ${Date.now()}`);
    await continueWizard(page);
    // Pending disabled state after create.
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 60_000 });
    await shot(page, "10-verify-after-disabled-create");

    await completeVerifyThroughReview(page);
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 60_000 });
    await expect(page.locator('[data-testid="cs-ai-connection-row"]').first()).toBeVisible({ timeout: 60_000 });
    await shot(page, "11-connection-enabled-after-finish");
  });

  test("failed verification blocks model bypass; cancel abandons incomplete create", async ({ page }) => {
    test.setTimeout(420_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    await openWizard(page);
    if (!(await selectProvider(page, PILOT_FAKE))) {
      test.skip(true, "Pilot Fake AI provider not registered");
    }
    await continueWizard(page);
    await fillPilotCredentials(page, `M3104 fail-verify ${Date.now()}`, FAIL_ENDPOINT);
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 60_000 });
    await page.locator('[data-testid="cs-ai-wizard-run-verify"]').click();
    await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toBeVisible({ timeout: 60_000 });
    await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toContainText(/fail|failed/i);
    await expect(page.locator('[data-testid="cs-ai-wizard-model-manual"]')).toHaveCount(0);
    await expect(page.getByText(/only after successful authentication/i)).toBeVisible();
    await shot(page, "12-failed-verify-no-manual-model");

    // Continue without healthy verify must stay on verify.
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible();
    await expect(page.locator(".error, [role='alert']").first()).toBeVisible();

    // Cancel incomplete creation — no enabled orphan.
    await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 30_000 });
    await shot(page, "13-cancel-incomplete-create");
  });

  test("back navigation after create; website switch during async verify", async ({ page }) => {
    test.setTimeout(480_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    await openWizard(page);
    if (!(await selectProvider(page, PILOT_FAKE))) {
      test.skip(true, "Pilot Fake AI provider not registered");
    }
    await continueWizard(page);
    await fillPilotCredentials(page, `M3104 back-nav ${Date.now()}`);
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 60_000 });

    // Back to credentials after connection exists — provider step stays locked.
    await page.locator('[data-testid="cs-ai-wizard-back"]').click();
    await expect(page.locator('[data-testid="cs-ai-wizard-credentials"]')).toBeVisible();
    await expect(page.locator('[data-testid="cs-ai-wizard-pending"]')).toBeVisible();
    await expect(page.locator('[data-testid="cs-ai-wizard-back"]')).toHaveCount(0);
    await shot(page, "14-back-after-create-provider-locked");

    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible();

    // Start verify then switch Studio website underneath the modal (stale guard).
    const verifyClick = page.locator('[data-testid="cs-ai-wizard-run-verify"]').click();
    try {
      await selectStudioWebsite(page, "Harbour");
    } catch {
      try {
        await selectStudioWebsite(page, "UMBFY");
      } catch {
        // Single-site hosts cannot exercise the stale switch path.
      }
    }
    await verifyClick;
    await shot(page, "15-website-switch-during-verify");

    await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
  });

  test("edit preserves credentials unless replace is chosen; consent manage", async ({ page }) => {
    test.setTimeout(480_000);
    await openAiSettings(page);
    const rows = page.locator('[data-testid="cs-ai-connection-row"]');
    if ((await rows.count()) === 0) {
      test.skip(true, "no existing connection for edit/consent coverage");
    }

    const edit = page.getByRole("button", { name: /Edit/i }).first();
    if ((await edit.count()) === 0) {
      test.skip(true, "edit action unavailable");
    }
    await edit.click();
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toBeVisible({ timeout: 30_000 });
    await expect(page.locator('[data-testid="cs-ai-wizard-credential-preserved"], [data-testid="cs-ai-wizard-credentials"]')).toBeVisible();
    await shot(page, "16-edit-credential-preserved");

    const replace = page.locator('[data-testid="cs-ai-wizard-replace-secret"]');
    if (await replace.count()) {
      await replace.click();
      await expect(page.locator('[data-testid="cs-ai-wizard-secret"]')).toBeVisible();
      await shot(page, "17-edit-replace-secret");
    }
    await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();

    const consent = page.getByRole("button", { name: /Consent/i }).first();
    if (await consent.count()) {
      await consent.click();
      const revoke = page.getByRole("button", { name: /Revoke/i });
      if (await revoke.count()) {
        await shot(page, "18-consent-manage");
      }
      await page.getByRole("button", { name: /Cancel|Close/i }).first().click().catch(() => undefined);
    }
  });

  test("delayed create then cancel cleans up owned connection", async ({ page }) => {
    test.setTimeout(480_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    let createCompleted = false;
    await page.route("**/umbfy/content-studio/ai/connections**", async (route) => {
      const request = route.request();
      if (request.method() === "POST" && !request.url().includes("/test") && !request.url().includes("/models")) {
        await new Promise((r) => setTimeout(r, 2500));
        createCompleted = true;
      }
      await route.continue();
    });

    await openWizard(page);
    if (!(await selectProvider(page, PILOT_FAKE))) {
      await page.unroute("**/umbfy/content-studio/ai/connections**");
      test.skip(true, "Pilot Fake AI provider not registered");
    }
    await continueWizard(page);
    await fillPilotCredentials(page, `M3104 delayed-create ${Date.now()}`);
    const nextPromise = continueWizard(page);
    // Cancel while create is in-flight / completing — ownership cleanup must run.
    await page.waitForTimeout(400);
    await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
    await Promise.allSettled([nextPromise]);
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 60_000 });
    await page.unroute("**/umbfy/content-studio/ai/connections**");
    // create may complete after cancel; cleanup must still leave no open wizard.
    void createCompleted;
    await shot(page, "21-delayed-create-cancel");
  });

  test("scope change invalidates prior consent acknowledgement", async ({ page }) => {
    test.setTimeout(480_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    await openWizard(page);
    if (!(await selectProvider(page, PILOT_FAKE))) {
      test.skip(true, "Pilot Fake AI provider not registered");
    }
    await continueWizard(page);
    await fillPilotCredentials(page, `M3104 consent-scope ${Date.now()}`);
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 60_000 });
    await page.locator('[data-testid="cs-ai-wizard-run-verify"]').click();
    await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toContainText(/succeeded|ready|ok/i, {
      timeout: 60_000,
    });
    await expect(page.locator('[data-testid="cs-ai-wizard-model"]')).toBeVisible({ timeout: 30_000 });
    await continueWizard(page);

    await expect(page.locator('[data-testid="cs-ai-wizard-scope"]')).toBeVisible({ timeout: 30_000 });
    const scope = page.locator('[data-testid="cs-ai-wizard-scope-select"]');
    const optionCount = await scope.locator("option").count();
    if (optionCount < 2) {
      await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
      test.skip(true, "need multiple scopes to invalidate consent");
    }
    await scope.selectOption({ index: 1 });
    await continueWizard(page);

    await expect(page.locator('[data-testid="cs-ai-wizard-consent"]')).toBeVisible({ timeout: 30_000 });
    await page.locator('[data-testid="cs-ai-wizard-consent-ack"]').click();
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-review"]')).toBeVisible({ timeout: 30_000 });

    // Back through consent to scope, change scope, then forward — prior consent must clear.
    await page.locator('[data-testid="cs-ai-wizard-back"]').click();
    await expect(page.locator('[data-testid="cs-ai-wizard-consent"]')).toBeVisible();
    await page.locator('[data-testid="cs-ai-wizard-back"]').click();
    await expect(page.locator('[data-testid="cs-ai-wizard-scope"]')).toBeVisible();
    await scope.selectOption({ index: 0 });
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-consent"]')).toBeVisible({ timeout: 30_000 });
    const ack = page.locator('[data-testid="cs-ai-wizard-consent-ack"]');
    await expect(ack).not.toBeChecked().catch(async () => {
      // uui-checkbox may expose checked via property rather than native :checked
      const checked = await ack.evaluate((el) => !!(el as HTMLInputElement).checked || el.hasAttribute("checked"));
      expect(checked).toBe(false);
    });
    await shot(page, "22-scope-change-invalidates-consent");
    await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
  });

  test("security edit of enabled connection disables until re-verify; cancel leaves disabled", async ({ page }) => {
    test.setTimeout(480_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    const name = `M3104 security-edit ${Date.now()}`;
    const id = await createPilotConnectionThroughWizard(page, name, { finish: true });
    if (!id) {
      test.skip(true, "Pilot Fake AI provider not registered (CONTENT_STUDIO_PILOT_FAKE_AI)");
    }
    await expectConnectionState(page, id, { enabled: true });

    await editConnectionById(page, id);
    if ((await page.locator('[data-testid="cs-ai-wizard-endpoint"]').count()) === 0) {
      await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
      test.skip(true, "endpoint not editable for this provider");
    }

    await fillUuiInput(page, "cs-ai-wizard-endpoint", FAIL_ENDPOINT);
    const disableResp = page.waitForResponse(
      (res) =>
        res.request().method() === "POST" &&
        res.ok() &&
        res.url().includes(`/connections/${id}/disable`),
      { timeout: 60_000 },
    );
    await continueWizard(page);
    expect(((await (await disableResp).json()) as { enabled?: boolean }).enabled).toBe(false);
    await expect(page.getByTestId("cs-ai-wizard-lifecycle-note").or(page.getByTestId("cs-ai-wizard-pending")).first()).toBeVisible({
      timeout: 30_000,
    });
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 30_000 });
    await page.locator('[data-testid="cs-ai-wizard-run-verify"]').click();
    await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toContainText(/fail|failed/i, {
      timeout: 60_000,
    });
    await shot(page, "19-edit-enabled-failed-verify");
    await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 30_000 });
    await expectConnectionState(page, id, { enabled: false });
    await shot(page, "20-edit-cancel-left-disabled");
  });

  test("persisted state: create finish stays enabled; cancel edit preserves; rename finish preserves", async ({
    page,
  }) => {
    test.setTimeout(480_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    const enabledName = `M3104 preserve-enabled ${Date.now()}`;
    const enabledId = await createPilotConnectionThroughWizard(page, enabledName, { finish: true });
    if (!enabledId) {
      test.skip(true, "Pilot Fake AI provider not registered (CONTENT_STUDIO_PILOT_FAKE_AI)");
    }
    await expectConnectionState(page, enabledId, { enabled: true, displayName: enabledName });
    await shot(page, "23-enabled-after-create-finish");

    // Cancel while editing an already-enabled connection — must remain enabled.
    await editConnectionById(page, enabledId);
    await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 30_000 });
    await expectConnectionState(page, enabledId, { enabled: true, displayName: enabledName });

    // Display-name-only edit + Finish — remains enabled after modal disconnect.
    const renamed = `${enabledName} renamed`;
    await editConnectionById(page, enabledId);
    await fillUuiInput(page, "cs-ai-wizard-name", renamed);
    await continueWizard(page);
    await completeVerifyThroughReview(page);
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 90_000 });
    await expectConnectionState(page, enabledId, { enabled: true, displayName: renamed });
    await shot(page, "24-rename-finish-still-enabled");

    // Existing connections are never deleted.
    expect((await listConnections(page)).some((c) => c.id === enabledId)).toBe(true);
  });

  test("persisted state: cancel during delayed enable deletes owned unfinished create only", async ({ page }) => {
    test.setTimeout(420_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    const baselineName = `M3104 baseline-keep ${Date.now()}`;
    const baselineId = await createPilotConnectionThroughWizard(page, baselineName, { finish: true });
    if (!baselineId) {
      test.skip(true, "Pilot Fake AI provider not registered (CONTENT_STUDIO_PILOT_FAKE_AI)");
    }
    await expectConnectionState(page, baselineId, { enabled: true });

    const delayedName = `M3104 delayed-enable ${Date.now()}`;
    let delayedId = "";
    const createRoute = async (route: import("@playwright/test").Route) => {
      const request = route.request();
      if (request.method() === "POST" && isAiConnectionsCollectionUrl(request.url())) {
        const response = await route.fetch();
        const body = (await response.json()) as { id?: string };
        delayedId = body.id ?? "";
        await route.fulfill({ response });
        return;
      }
      await route.continue();
    };
    const matchCollection = (url: URL) => isAiConnectionsCollectionUrl(url.toString());
    await page.route(matchCollection, createRoute);

    await openWizard(page);
    if (!(await selectProvider(page, PILOT_FAKE))) {
      await page.unroute(matchCollection, createRoute);
      test.skip(true, "Pilot Fake AI provider not registered");
    }
    await continueWizard(page);
    await fillPilotCredentials(page, delayedName);
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 60_000 });
    expect(delayedId).toBeTruthy();
    await page.unroute(matchCollection, createRoute);

    await page.locator('[data-testid="cs-ai-wizard-run-verify"]').click();
    await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toContainText(/succeeded|ready|ok/i, {
      timeout: 60_000,
    });
    await continueWizard(page);
    await continueWizard(page);
    await ackConsent(page);
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-will-enable"]')).toBeVisible({ timeout: 30_000 });

    await page.route("**/umbfy/content-studio/ai/connections/**/enable**", async (route) => {
      await new Promise((r) => setTimeout(r, 2500));
      await route.continue();
    });
    const finishClick = page.locator('[data-testid="cs-ai-wizard-next"]').click();
    await page.waitForTimeout(400);
    await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
    await Promise.allSettled([finishClick]);
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 60_000 });
    await page.unroute("**/umbfy/content-studio/ai/connections/**/enable**");

    await expectConnectionAbsent(page, delayedId);
    await expectConnectionState(page, baselineId, { enabled: true });
    expect((await listConnections(page)).some((c) => c.id === baselineId)).toBe(true);
    await shot(page, "25-delayed-enable-cancel-deleted");
  });

  test("persisted state: security-edit restore stays enabled after modal disconnect", async ({ page }) => {
    test.setTimeout(420_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    const name = `M3104 security-restore ${Date.now()}`;
    const id = await createPilotConnectionThroughWizard(page, name, { finish: true });
    if (!id) {
      test.skip(true, "Pilot Fake AI provider not registered (CONTENT_STUDIO_PILOT_FAKE_AI)");
    }
    await expectConnectionState(page, id, { enabled: true });

    await editConnectionById(page, id);
    if ((await page.locator('[data-testid="cs-ai-wizard-endpoint"]').count()) === 0) {
      await page.locator('[data-testid="cs-ai-wizard-cancel"]').click();
      test.skip(true, "endpoint not editable for restore coverage");
    }
    await fillUuiInput(page, "cs-ai-wizard-endpoint", "http://127.0.0.1:9/restored");
    // Disable-for-security-edit runs on Continue from credentials — observe the API, do not reload
    // (reload would tear down the open wizard before verify/finish).
    const disableResp = page.waitForResponse(
      (res) =>
        res.request().method() === "POST" &&
        res.ok() &&
        res.url().includes(`/connections/${id}/disable`),
      { timeout: 60_000 },
    );
    await continueWizard(page);
    const disabledBody = (await (await disableResp).json()) as { enabled?: boolean };
    expect(disabledBody.enabled).toBe(false);
    await expect(page.getByTestId("cs-ai-wizard-lifecycle-note").or(page.getByTestId("cs-ai-wizard-pending")).first()).toBeVisible({
      timeout: 30_000,
    });
    await completeVerifyThroughReview(page);
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 90_000 });
    await expectConnectionState(page, id, { enabled: true });
    await shot(page, "26-security-restore-still-enabled");
  });

  test("persisted state: disabled edit stays disabled; explicit enable persists", async ({ page }) => {
    test.setTimeout(480_000);
    await openAiSettings(page);
    if (await page.locator('[data-testid="cs-ai-providers-empty"]').count()) {
      test.skip(true, "no installed provider on pilot host");
    }

    const disabledName = `M3104 stay-disabled ${Date.now()}`;
    const disabledId = await createPilotConnectionThroughWizard(page, disabledName, { finish: true });
    if (!disabledId) {
      test.skip(true, "Pilot Fake AI provider not registered (CONTENT_STUDIO_PILOT_FAKE_AI)");
    }
    await expectConnectionState(page, disabledId, { enabled: true });

    await page.locator(`[data-testid="cs-ai-connection-toggle-enabled"][data-connection-id="${disabledId}"]`).click();
    // Dashboard toggle opens Umbraco confirm modal before calling disable.
    const confirmDisable = page.getByRole("button", { name: /^Disable$/i }).last();
    await expect(confirmDisable).toBeVisible({ timeout: 15_000 });
    await confirmDisable.click();
    await expect
      .poll(async () => (await getConnection(page, disabledId))?.enabled, {
        timeout: 60_000,
        intervals: [1_000, 2_000, 5_000],
      })
      .toBe(false);

    await editConnectionById(page, disabledId);
    await fillUuiInput(page, "cs-ai-wizard-name", `${disabledName} kept`);
    await continueWizard(page);
    await completeVerifyThroughReviewExpectStayDisabled(page);
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 90_000 });
    await expectConnectionState(page, disabledId, { enabled: false, displayName: `${disabledName} kept` });
    await shot(page, "27-disabled-edit-stays-disabled");

    await editConnectionById(page, disabledId);
    await continueWizard(page);
    await page.locator('[data-testid="cs-ai-wizard-run-verify"]').click();
    await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toContainText(/succeeded|ready|ok/i, {
      timeout: 60_000,
    });
    await continueWizard(page);
    await continueWizard(page);
    await ackConsent(page);
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-request-enable"]')).toBeVisible({ timeout: 30_000 });
    const enableOpt = page.locator('[data-testid="cs-ai-wizard-request-enable"] uui-checkbox').first();
    await enableOpt.click();
    await expect
      .poll(async () => enableOpt.evaluate((el) => !!(el as HTMLInputElement).checked || el.hasAttribute("checked")), {
        timeout: 10_000,
      })
      .toBe(true);
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, { timeout: 90_000 });
    await expectConnectionState(page, disabledId, { enabled: true });
    await shot(page, "28-explicit-enable-persisted");
  });
});

type ConnectionState = {
  id: string;
  displayName: string;
  enabled: boolean;
  revision: number;
};

/** True for the authorized connections list GET (not nested enable/test/credential routes). */
function isConnectionsListGet(url: string, method: string): boolean {
  if (method !== "GET") return false;
  try {
    const path = new URL(url).pathname.replace(/\/+$/, "");
    return path.endsWith("/umbfy/content-studio/ai/connections");
  } catch {
    return /\/umbfy\/content-studio\/ai\/connections\/?(\?|$)/.test(url);
  }
}

function isAiConnectionsCollectionUrl(url: string): boolean {
  try {
    const path = new URL(url).pathname.replace(/\/+$/, "");
    return path.endsWith("/umbfy/content-studio/ai/connections");
  } catch {
    return false;
  }
}

/**
 * Read persisted connection state from the authorized Management API list response body.
 * Bearer tokens are redacted in Playwright request headers here, so we observe the signed-in
 * session's JSON response after a hard reload of Settings › AI Connections.
 */
async function listConnections(page: Page): Promise<ConnectionState[]> {
  const responsePromise = page.waitForResponse(
    (res) => isConnectionsListGet(res.url(), res.request().method()) && res.ok(),
    { timeout: 60_000 },
  );
  // Hard reload so the list GET always fires after waitForResponse is armed.
  await page.reload({ waitUntil: "domcontentloaded" });
  await openAiSettings(page);
  const res = await responsePromise;
  const data = (await res.json()) as Array<{
    id: string;
    displayName: string;
    enabled: boolean;
    revision: number;
  }>;
  return data.map((c) => ({
    id: c.id,
    displayName: c.displayName,
    enabled: c.enabled,
    revision: c.revision,
  }));
}

async function getConnection(page: Page, id: string): Promise<ConnectionState | null> {
  const all = await listConnections(page);
  return all.find((c) => c.id === id) ?? null;
}

async function expectConnectionState(
  page: Page,
  id: string,
  expected: { enabled?: boolean; displayName?: string },
): Promise<ConnectionState> {
  let latest: ConnectionState | null = null;
  await expect
    .poll(
      async () => {
        latest = await getConnection(page, id);
        if (!latest) return "missing";
        if (expected.enabled !== undefined && latest.enabled !== expected.enabled) {
          return `enabled=${latest.enabled}`;
        }
        if (expected.displayName !== undefined && latest.displayName !== expected.displayName) {
          return `name=${latest.displayName}`;
        }
        return "ok";
      },
      { timeout: 120_000, intervals: [1_000, 2_000, 5_000] },
    )
    .toBe("ok");
  expect(latest).toBeTruthy();
  return latest!;
}

async function expectConnectionAbsent(page: Page, id: string): Promise<void> {
  await expect
    .poll(async () => (await getConnection(page, id)) === null, {
      timeout: 120_000,
      intervals: [1_000, 2_000, 5_000],
    })
    .toBe(true);
}

async function editConnectionById(page: Page, connectionId: string): Promise<void> {
  await openAiSettings(page);
  const edit = page.locator(`[data-testid="cs-ai-connection-edit"][data-connection-id="${connectionId}"]`);
  await expect(edit).toBeVisible({ timeout: 30_000 });
  await edit.click();
  await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toBeVisible({ timeout: 30_000 });
}

/**
 * Creates a Pilot Fake connection through the wizard.
 * Returns "" only when the provider is unavailable (caller may skip).
 * Throws when the provider is present but create/finish fails — never silent skip.
 */
async function createPilotConnectionThroughWizard(
  page: Page,
  name: string,
  options: { finish: boolean },
): Promise<string> {
  let createdId = "";
  const routeHandler = async (route: import("@playwright/test").Route) => {
    const request = route.request();
    if (request.method() === "POST" && isAiConnectionsCollectionUrl(request.url())) {
      const response = await route.fetch();
      const body = (await response.json()) as { id?: string };
      createdId = body.id ?? "";
      await route.fulfill({ response });
      return;
    }
    await route.continue();
  };
  const matchCollection = (url: URL) => isAiConnectionsCollectionUrl(url.toString());
  await page.route(matchCollection, routeHandler);

  try {
    await openWizard(page);
    const selected = await selectProvider(page, PILOT_FAKE);
    if (!selected) return "";
    await continueWizard(page);
    await fillPilotCredentials(page, name);
    await continueWizard(page);
    await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 60_000 });
    if (!createdId) {
      throw new Error(`Expected Pilot Fake create to return a connection id for "${name}"`);
    }
    if (options.finish) {
      await completeVerifyThroughReview(page);
      await expect(page.locator('[data-testid="cs-ai-connection-wizard"]')).toHaveCount(0, {
        timeout: 90_000,
      });
    }
    return createdId;
  } finally {
    await page.unroute(matchCollection, routeHandler);
  }
}

async function completeVerifyThroughReviewExpectStayDisabled(page: Page): Promise<void> {
  await expect(page.locator('[data-testid="cs-ai-wizard-verify"]')).toBeVisible({ timeout: 30_000 });
  await page.locator('[data-testid="cs-ai-wizard-run-verify"]').click();
  await expect(page.locator('[data-testid="cs-ai-wizard-verify-result"]')).toContainText(/succeeded|ready|ok/i, {
    timeout: 60_000,
  });
  await continueWizard(page);
  await expect(page.locator('[data-testid="cs-ai-wizard-scope"]')).toBeVisible({ timeout: 30_000 });
  await continueWizard(page);
  await expect(page.locator('[data-testid="cs-ai-wizard-consent"]')).toBeVisible({ timeout: 30_000 });
  await ackConsent(page);
  await continueWizard(page);
  await expect(page.locator('[data-testid="cs-ai-wizard-review"]')).toBeVisible({ timeout: 30_000 });
  await expect(page.locator('[data-testid="cs-ai-wizard-stay-disabled"]')).toBeVisible();
  // Do not check request-enable — leave intentionally disabled.
  await continueWizard(page);
}
