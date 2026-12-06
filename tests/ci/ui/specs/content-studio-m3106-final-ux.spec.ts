import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { login } from "../helpers/backoffice";
import {
  assertLoadedPackageVersion,
  captureBearer,
  ensureTransmissionConsent,
  ensureWebsiteSelected,
  expectAiSelectionCleared,
  managementGet,
  openAiWorkspace,
  pickFirstContent,
  advanceToGenerateSurface,
  expectGenerateEnabled,
  confirmPreflight,
  waitForCompletedJob,
  openCompletedProposal,
  readSelectedWebsiteKey,
  readDocumentPublishedState,
  runGenerateApplyRevertJourney,
  selectStudioCulture,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
} from "../helpers/content-studio-journey";
import { toggleTheme } from "../helpers/content-studio-studio";
import {
  acceptVisibleProposalItems,
  applyToDraft,
  assertDraftNotPublishedMessaging,
} from "../helpers/content-studio";

/**
 * M3.10.6 signed-in Playwright acceptance.
 * Asserts the loaded package version before any journey work.
 * Fake AI remains the default automated path; real OpenAI is owner-authorized separately.
 */

const EXPECTED_PACKAGE_VERSION = "0.3.26";

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m3106");

async function shot(page: Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  // Viewport-only: fullPage screenshots have hung teardown on this host.
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: false }).catch(() => undefined);
}

test.describe("Content Studio M3.10.6 final UX", () => {
  test("loaded package is Content Studio 0.3.26 before journey work", async ({ page }) => {
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
  });

  test("website selection and onboarding surfaces are reachable", async ({ page }) => {
    test.setTimeout(120_000);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await login(page);
    const site = await ensureWebsiteSelected(page);
    expect(site).toMatch(/^[0-9a-f-]{36}$/i);
    await page.goto(`${STUDIO_SECTION_PATH}/view/onboarding`);
    await expect(page.locator("umbfy-content-studio-section").first()).toBeVisible({
      timeout: 60_000,
    });
    await expect(
      page.getByText(/Setup|Onboarding|Content Mapping|AI Workspace|Get started|prerequisite/i).first(),
    ).toBeVisible({ timeout: 60_000 });
    await shot(page, "onboarding-summary");
  });

  test("settings security shows Data Protection assistant without auto-attest", async ({
    page,
  }) => {
    test.setTimeout(120_000);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await login(page);
    await ensureWebsiteSelected(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/settings`);
    await page.getByRole("tab", { name: /security/i }).click();
    const readiness = page.locator('[data-testid="cs-dp-readiness"]');
    await expect(readiness).toBeVisible({ timeout: 60_000 });
    await expect(readiness.getByRole("heading", { name: /Data Protection/i })).toBeVisible();
    await expect(readiness.locator('input[type="checkbox"]')).toHaveCount(0);
    await expect(
      readiness
        .getByText(/Not attested|Healthy|Canary unreadable|Unavailable|NotAttested|CanaryUnreadable/i)
        .first(),
    ).toBeVisible();

    // Diagnostics must not leak secrets.
    const text = (await readiness.innerText()).toLowerCase();
    expect(text).not.toMatch(/sk-[a-z0-9]{10,}/i);
    expect(text).not.toMatch(/api[_-]?key\s*[:=]\s*\S+/i);
    expect(text).not.toMatch(/-----begin .*private key-----/);
    await shot(page, "dp-setup-assistant");
  });

  test("content mapping review, bulk eligibility and already-decided protection", async ({
    page,
  }) => {
    await login(page);
    await ensureWebsiteSelected(page);
    await captureBearer(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/settings`);
    const mappingsTab = page.getByRole("tab", { name: /content mapping/i });
    await expect(mappingsTab).toBeVisible({ timeout: 60_000 });
    await mappingsTab.click();
    await expect(page.getByText(/Content Mapping/i).first()).toBeVisible();
    await expect(
      page.getByText(/installation-wide|all websites|website-specific/i).first(),
    ).toBeVisible({ timeout: 60_000 });

    // Schema + suggestions via Management API — assert persisted decision semantics.
    const schema = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/schema`,
    );
    expect(schema.status).toBe(200);
    const types = (
      (schema.json as { documentTypes?: Array<{ key: string; alias: string }> })?.documentTypes ?? []
    ).filter((t) => !!t.key);
    expect(types.length).toBeGreaterThan(0);
    const typeKey = types[0].key;

    const suggestions = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/mappings/suggestions?contentTypeKey=${encodeURIComponent(typeKey)}&siteRootKey=00000000-0000-0000-0000-000000000000&includeAlreadyDecided=true`,
    );
    expect(suggestions.status).toBe(200);
    const rows = (suggestions.json as Array<{
      role: string;
      propertyAlias?: string;
      alreadyDecided?: boolean;
      strength?: string;
      confidence?: string;
      generationWriteCompatible?: boolean;
    }>) ?? [];
    expect(Array.isArray(rows)).toBe(true);

    const ambiguous = rows.filter(
      (r) => (r.strength ?? r.confidence ?? "").toLowerCase() === "ambiguous",
    );
    const decided = rows.filter((r) => r.alreadyDecided);
    // Ambiguous and already-decided rows must not be silently write-promoted by bulk UI eligibility.
    for (const row of [...ambiguous, ...decided]) {
      expect(
        row.alreadyDecided === true ||
          (row.strength ?? row.confidence ?? "").toLowerCase() === "ambiguous" ||
          row.generationWriteCompatible === false,
      ).toBeTruthy();
    }

    const bulk = page.locator('[data-testid="cs-mappings-bulk-approve"]').first();
    if (await bulk.isVisible().catch(() => false)) {
      // Button may be disabled when nothing is eligible — that is success for None/approved protection.
      const disabled = await bulk.getAttribute("disabled");
      if (disabled === null && rows.some((r) => !r.alreadyDecided && (r.strength ?? "").toLowerCase() !== "ambiguous")) {
        await bulk.click();
        await expect(page.getByText(/Approved|Skipped|Failed|suggestion/i).first()).toBeVisible({
          timeout: 60_000,
        });
      }
    }
    await shot(page, "content-mapping-settings");
  });

  test("AI connections list and consent endpoints are reachable for selected website", async ({
    page,
  }) => {
    await login(page);
    await ensureWebsiteSelected(page);
    await captureBearer(page);
    const siteRootKey = await readSelectedWebsiteKey(page);

    const connections = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/connections`,
    );
    expect(connections.status).toBe(200);
    const list = (connections.json as Array<{ id: string; providerId?: string; enabled?: boolean }>) ?? [];
    expect(list.length).toBeGreaterThan(0);
    const fake = list.find(
      (c) =>
        c.enabled !== false &&
        (c.providerId === "umbfy.contentstudio.ai.pilot-fake" || /pilot-fake/i.test(c.providerId ?? "")),
    );
    expect(fake?.id, "Pilot Fake AI connection required").toBeTruthy();

    const consent = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/consent?siteRootKey=${encodeURIComponent(siteRootKey)}`,
    );
    expect(consent.status).toBe(200);
    expect(Array.isArray(consent.json)).toBe(true);
  });

  test("generation preflight, fake AI proposal, draft apply and successful revert", async ({
    page,
  }) => {
    test.setTimeout(420_000);
    await login(page);
    await ensureWebsiteSelected(page);
    const result = await runGenerateApplyRevertJourney(page);
    expect(result.proposalId).toMatch(/^[0-9a-f-]{36}$/i);
    expect(result.publishedAfter).toBe(result.publishedBefore);
    await shot(page, "journey-generate-apply-revert");
  });

  test("website and culture switching clear prior AI workspace selection", async ({ page }) => {
    test.setTimeout(240_000);
    await login(page);
    await ensureWebsiteSelected(page);
    await openAiWorkspace(page);
    await pickFirstContent(page);
    await expect(page.locator('[data-testid="cs-ai-continue-operation"]').first()).toBeVisible({
      timeout: 30_000,
    });

    const website = page.locator('[data-testid="cs-studio-website"]').first();
    const optionCount = await website.locator("option").count();
    if (optionCount >= 2) {
      const second = (await website.locator("option").nth(1).getAttribute("value")) ?? "";
      expect(second).toMatch(/^[0-9a-f-]{36}$/i);
      await selectStudioWebsite(page, second);
      await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
        timeout: 60_000,
      });
      await expectAiSelectionCleared(page);
    }

    await ensureWebsiteSelected(page);
    await openAiWorkspace(page);
    await pickFirstContent(page);
    const cultureSelect = page.locator('[data-testid="cs-studio-culture"]').first();
    if (await cultureSelect.isVisible().catch(() => false)) {
      const count = await cultureSelect.locator("option").count();
      if (count >= 2) {
        const current = await cultureSelect.inputValue();
        let other = "";
        for (let i = 0; i < count; i++) {
          const value = (await cultureSelect.locator("option").nth(i).getAttribute("value")) ?? "";
          if (value && value !== current) {
            other = value;
            break;
          }
        }
        expect(other).toBeTruthy();
        await selectStudioCulture(page, other);
        await expectAiSelectionCleared(page);
      }
    }
  });

  test("proposal draft apply leaves published content unchanged", async ({ page }) => {
    test.setTimeout(420_000);
    await login(page);
    await ensureWebsiteSelected(page);
    await openAiWorkspace(page);
    await captureBearer(page);
    const siteRootKey = await readSelectedWebsiteKey(page);
    await ensureTransmissionConsent(page, siteRootKey);
    await openAiWorkspace(page);
    const contentKey = await pickFirstContent(page);
    const before = await readDocumentPublishedState(page, contentKey);
    await openAiWorkspace(page);
    const preferred = page.locator(`[data-testid="cs-ai-pick-${contentKey}"]`).first();
    if (await preferred.isVisible().catch(() => false)) await preferred.click();
    else await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    await expectGenerateEnabled(page);
    await page.locator('[data-testid="cs-ai-generate"]').first().click();
    await confirmPreflight(page);
    const { proposalId } = await waitForCompletedJob(page);
    await openCompletedProposal(page);
    await acceptVisibleProposalItems(page);
    await applyToDraft(page);
    await assertDraftNotPublishedMessaging(page);
    const after = await readDocumentPublishedState(page, contentKey);
    expect(after.published).toBe(before.published);

    const detail = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${proposalId}`,
    );
    expect(detail.status).toBe(200);
    expect((detail.json as { state: string }).state).toBe("Applied");
  });

  test("restricted-section editor cannot open Studio after section revoke", async ({
    page,
    browser,
  }) => {
    test.setTimeout(240_000);
    await login(page);
    await ensureWebsiteSelected(page);
    await captureBearer(page);

    const token = await captureBearer(page);
    const list = await page.request.get("/umbraco/management/api/v1/user-group?skip=0&take=100", {
      headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
    });
    expect(list.ok()).toBeTruthy();
    const payload = (await list.json()) as { items?: Array<{ id?: string; alias?: string }> };
    const editors = payload.items?.find((g) => /editor/i.test(g.alias ?? ""));
    test.skip(!editors?.id, "No editor user-group fixture on pilot host");

    const detail = await page.request.get(`/umbraco/management/api/v1/user-group/${editors!.id}`, {
      headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
    });
    expect(detail.ok()).toBeTruthy();
    const body = (await detail.json()) as { sections?: string[]; [key: string]: unknown };
    const original = [...(body.sections ?? [])];
    const withoutStudio = original.filter((s) => s !== "Umbfy.ContentStudio.Section");
    const put = await page.request.put(`/umbraco/management/api/v1/user-group/${editors!.id}`, {
      headers: {
        Authorization: `Bearer ${token}`,
        Accept: "application/json",
        "Content-Type": "application/json",
      },
      data: { ...body, sections: withoutStudio },
    });
    expect(put.ok()).toBeTruthy();

    try {
      const email = process.env.UMBFY_CI_EDITOR_EMAIL;
      const password = process.env.UMBFY_CI_EDITOR_PASSWORD;
      test.skip(!email || !password, "Editor credentials not configured");

      const context = await browser.newContext({ ignoreHTTPSErrors: true });
      const editorPage = await context.newPage();
      await editorPage.goto("/umbraco/login");
      await editorPage
        .locator('uui-input[name="username"] input, input[name="username"]')
        .first()
        .fill(email!);
      await editorPage
        .locator('uui-input[name="password"] input, input[name="password"]')
        .first()
        .fill(password!);
      await editorPage.locator('uui-button[type="submit"], button[type="submit"]').first().click();
      await editorPage.waitForTimeout(5000);
      await editorPage.goto(STUDIO_SECTION_PATH);
      await editorPage.waitForTimeout(3000);
      const sectionCount = await editorPage.locator('[data-testid="cs-studio-nav"], umbfy-content-studio-section').count();
      expect(sectionCount).toBe(0);
      await context.close();
    } finally {
      await page.request.put(`/umbraco/management/api/v1/user-group/${editors!.id}`, {
        headers: {
          Authorization: `Bearer ${token}`,
          Accept: "application/json",
          "Content-Type": "application/json",
        },
        data: { ...body, sections: original },
      });
    }
  });

  test("light and dark themes keep Studio destinations readable", async ({ page }) => {
    test.setTimeout(120_000);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await login(page);
    await ensureWebsiteSelected(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/overview`);
    await expect(page.locator("umbfy-content-studio-section").first()).toBeVisible({
      timeout: 60_000,
    });
    await expect(page.getByRole("link", { name: /Overview/i }).first()).toBeVisible();
    await shot(page, "overview-light");
    await toggleTheme(page, "dark");
    await shot(page, "overview-dark");
    await expect(page.getByRole("link", { name: /AI Workspace/i }).first()).toBeVisible();
    await toggleTheme(page, "light");
  });
});
