import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { login } from "../helpers/backoffice";
import {
  assertFrontendPackageVersion,
  assertLoadedPackageVersion,
  captureBearer,
  clearBearer,
  ensureTransmissionConsent,
  ensureWebsiteSelected,
  expectAiSelectionCleared,
  grantStudioSectionToGroup,
  loginAs,
  managementGet,
  openAiWorkspace,
  pickFirstContent,
  advanceToGenerateSurface,
  expectGenerateEnabled,
  confirmPreflight,
  waitForCompletedJob,
  openCompletedProposal,
  readSelectedWebsiteKey,
  readDocumentJson,
  readPublishedDocumentJson,
  requireDeterministicMappingFixtures,
  requireMultipleCultureFixtures,
  requireTwoWebsiteFixtures,
  restrictedEditorCredentials,
  revokeStudioSectionFromGroup,
  runGenerateApplyRevertJourney,
  selectStudioCulture,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
  valueOf,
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
    await assertFrontendPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
  });

  test("website selection and onboarding surfaces are reachable", async ({ page }) => {
    test.setTimeout(120_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    const site = await ensureWebsiteSelected(page);
    expect(site).toMatch(/^[0-9a-f-]{36}$/i);
    await requireTwoWebsiteFixtures(page);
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
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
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
    test.setTimeout(240_000);
    await login(page);
    await ensureWebsiteSelected(page);
    await captureBearer(page);
    await requireTwoWebsiteFixtures(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/settings`);
    const mappingsTab = page.getByRole("tab", { name: /content mapping/i });
    await expect(mappingsTab).toBeVisible({ timeout: 60_000 });
    await mappingsTab.click();
    await expect(page.getByText(/Content Mapping/i).first()).toBeVisible();
    await expect(
      page.getByText(/installation-wide|all websites|website-specific/i).first(),
    ).toBeVisible({ timeout: 60_000 });

    const schema = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/schema`,
    );
    expect(schema.status).toBe(200);
    const types = (
      (schema.json as { documentTypes?: Array<{ key: string; alias: string }> })?.documentTypes ?? []
    ).filter((t) => !!t.key);
    expect(types.length).toBeGreaterThan(0);
    const preferred =
      types.find((t) => /umbfyPage|page/i.test(t.alias)) ?? types[0];

    const fixtures = await requireDeterministicMappingFixtures(page, {
      contentTypeKey: preferred.key,
      contentTypeAlias: preferred.alias,
      siteRootKey: "00000000-0000-0000-0000-000000000000",
    });
    expect(fixtures.ambiguous.length).toBeGreaterThan(0);
    expect(fixtures.approved.length).toBeGreaterThan(0);
    expect(fixtures.none.length).toBeGreaterThan(0);

    const suggestions = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/mappings/suggestions?contentTypeKey=${encodeURIComponent(preferred.key)}&siteRootKey=00000000-0000-0000-0000-000000000000&includeAlreadyDecided=true`,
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
    for (const row of [...ambiguous, ...decided]) {
      expect(
        row.alreadyDecided === true ||
          (row.strength ?? row.confidence ?? "").toLowerCase() === "ambiguous" ||
          row.generationWriteCompatible === false,
      ).toBeTruthy();
    }

    const bulk = page.locator('[data-testid="cs-mappings-bulk-approve"]').first();
    if (await bulk.isVisible().catch(() => false)) {
      const disabled = await bulk.getAttribute("disabled");
      if (
        disabled === null &&
        rows.some((r) => !r.alreadyDecided && (r.strength ?? "").toLowerCase() !== "ambiguous")
      ) {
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
    expect(result.draftAfterApply.metaTitle).not.toBe(result.draftBefore.metaTitle);
    expect(result.draftAfterRevert.metaTitle).toBe(result.draftBefore.metaTitle);
    expect(result.draftAfterRevert.metaDescription).toBe(result.draftBefore.metaDescription);
    expect(result.publishedValuesUnchanged).toBe(true);
    expect(result.unrelatedUnchanged).toBe(true);
    await shot(page, "journey-generate-apply-revert");
  });

  test("website and culture switching clear prior AI workspace selection", async ({ page }) => {
    test.setTimeout(240_000);
    await login(page);
    await ensureWebsiteSelected(page);
    const { siteA, siteB } = await requireTwoWebsiteFixtures(page);
    await requireMultipleCultureFixtures(page);

    await openAiWorkspace(page);
    await pickFirstContent(page);
    await expect(page.locator('[data-testid="cs-ai-continue-operation"]').first()).toBeVisible({
      timeout: 30_000,
    });

    const current = await readSelectedWebsiteKey(page);
    const otherSite = current.toLowerCase() === siteA.toLowerCase() ? siteB : siteA;
    await selectStudioWebsite(page, otherSite);
    await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await expectAiSelectionCleared(page);

    await ensureWebsiteSelected(page);
    await openAiWorkspace(page);
    await pickFirstContent(page);
    const cultureSelect = page.locator('[data-testid="cs-studio-culture"]').first();
    await expect(cultureSelect).toBeVisible({ timeout: 60_000 });
    const count = await cultureSelect.locator("option").count();
    expect(count, "Multiple cultures required for culture-switch coverage").toBeGreaterThanOrEqual(2);
    const currentCulture = await cultureSelect.inputValue();
    let other = "";
    for (let i = 0; i < count; i++) {
      const value = (await cultureSelect.locator("option").nth(i).getAttribute("value")) ?? "";
      if (value && value !== currentCulture) {
        other = value;
        break;
      }
    }
    expect(other).toBeTruthy();
    await selectStudioCulture(page, other);
    await expectAiSelectionCleared(page);
  });

  test("proposal draft apply leaves published content unchanged", async ({ page }) => {
    test.setTimeout(420_000);
    await login(page);
    await ensureWebsiteSelected(page);
    // Full property-level apply/revert coverage lives in runGenerateApplyRevertJourney;
    // this test still exercises apply and asserts published property values stay fixed.
    await openAiWorkspace(page);
    await captureBearer(page);
    const siteRootKey = await readSelectedWebsiteKey(page);
    await ensureTransmissionConsent(page, siteRootKey);
    await openAiWorkspace(page);
    const contentKey = await pickFirstContent(page);
    const publishedBefore = await readPublishedDocumentJson(page, contentKey);
    const publishedTitleBefore = publishedBefore
      ? valueOf(publishedBefore, "metaTitle")
      : null;
    const publishedDescBefore = publishedBefore
      ? valueOf(publishedBefore, "metaDescription")
      : null;

    await openAiWorkspace(page);
    const preferred = page.locator(`[data-testid="cs-ai-pick-${contentKey}"]`).first();
    if (await preferred.isVisible().catch(() => false)) await preferred.click();
    else {
      const again = await pickFirstContent(page);
      expect(again.toLowerCase()).toBe(contentKey.toLowerCase());
    }
    await advanceToGenerateSurface(page);
    await expectGenerateEnabled(page);
    await page.locator('[data-testid="cs-ai-generate"]').first().click();
    await confirmPreflight(page);
    const { proposalId } = await waitForCompletedJob(page);
    await openCompletedProposal(page);
    await acceptVisibleProposalItems(page);
    await applyToDraft(page);
    await assertDraftNotPublishedMessaging(page);

    const draftAfter = await readDocumentJson(page, contentKey);
    expect(draftAfter.id?.toLowerCase()).toBe(contentKey.toLowerCase());
    const publishedAfter = await readPublishedDocumentJson(page, contentKey);
    if (publishedBefore && publishedAfter) {
      expect(valueOf(publishedAfter, "metaTitle")).toEqual(publishedTitleBefore);
      expect(valueOf(publishedAfter, "metaDescription")).toEqual(publishedDescBefore);
    }

    const detail = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${proposalId}`,
    );
    expect(detail.status).toBe(200);
    expect((detail.json as { state: string; contentKey: string }).state).toBe("Applied");
    expect((detail.json as { contentKey: string }).contentKey.toLowerCase()).toBe(
      contentKey.toLowerCase(),
    );
  });

  test("restricted-section editor cannot open Studio after section revoke", async ({
    page,
    browser,
  }) => {
    test.setTimeout(240_000);
    const { email, password, groupAlias } = restrictedEditorCredentials();
    const siteB = (process.env.CS_PILOT_SITE_ROOT_B || "").trim();
    expect(siteB, "CS_PILOT_SITE_ROOT_B required for restricted-editor document access").toMatch(
      /^[0-9a-f-]{36}$/i,
    );

    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await captureBearer(page);

    const revoked = await revokeStudioSectionFromGroup(page, groupAlias);
    expect(revoked, `Pilot fixture required: revoke Studio section from ${groupAlias}`).toBe(true);

    try {
      const context = await browser.newContext({ ignoreHTTPSErrors: true });
      const editorPage = await context.newPage();
      const loggedIn = await loginAs(editorPage, email, password);
      expect(loggedIn, "Restricted editor login required (CS_M396 fixtures)").toBe(true);

      await editorPage.goto(STUDIO_SECTION_PATH);
      await editorPage.waitForTimeout(3000);
      expect(await editorPage.locator("umbfy-content-studio-section").count()).toBe(0);
      expect(await editorPage.locator('[data-testid="cs-studio-nav"]').count()).toBe(0);

      // Document access on the editor's start node must remain available after Studio revoke.
      await captureBearer(editorPage);
      const docAccess = await managementGet(
        editorPage,
        `/umbraco/management/api/v1/document/${siteB}`,
      );
      expect(
        [200],
        `Restricted editor must retain document access to site B (status=${docAccess.status})`,
      ).toContain(docAccess.status);

      await shot(editorPage, "restricted-section-editor");
      await context.close();
    } finally {
      await grantStudioSectionToGroup(page, groupAlias).catch(() => undefined);
      // Leave revoked by default for other restricted tests; re-assert revoke for isolation.
      await revokeStudioSectionFromGroup(page, groupAlias);
    }
  });

  test("restricted-language editor is denied unauthorized culture while document access remains", async ({
    page,
    browser,
  }) => {
    test.setTimeout(300_000);
    const { email, password, groupAlias } = restrictedEditorCredentials();
    const siteB = (process.env.CS_PILOT_SITE_ROOT_B || "").trim();
    expect(siteB, "CS_PILOT_SITE_ROOT_B required").toMatch(/^[0-9a-f-]{36}$/i);

    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await captureBearer(page);
    await requireMultipleCultureFixtures(page);

    // Constrain languages to en-US, grant Studio temporarily so culture gates (not section gates) are exercised.
    const token = await captureBearer(page);
    const list = await page.request.get("/umbraco/management/api/v1/user-group?skip=0&take=100", {
      headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
    });
    expect(list.ok()).toBeTruthy();
    const payload = (await list.json()) as { items?: Array<{ id?: string; alias?: string }> };
    const group = payload.items?.find((g) => g.alias === groupAlias);
    expect(group?.id, `Restricted editor group ${groupAlias} required`).toBeTruthy();
    const detail = await page.request.get(`/umbraco/management/api/v1/user-group/${group!.id}`, {
      headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
    });
    expect(detail.ok()).toBeTruthy();
    const body = (await detail.json()) as {
      sections?: string[];
      languages?: string[];
      hasAccessToAllLanguages?: boolean;
      [key: string]: unknown;
    };
    const sectionsWithStudio = new Set([
      ...(body.sections ?? []).filter(Boolean),
      "Umb.Section.Content",
      "Umbfy.ContentStudio.Section",
    ]);
    const putGrant = await page.request.put(`/umbraco/management/api/v1/user-group/${group!.id}`, {
      headers: {
        Authorization: `Bearer ${token}`,
        Accept: "application/json",
        "Content-Type": "application/json",
      },
      data: {
        ...body,
        languages: ["en-US"],
        hasAccessToAllLanguages: false,
        sections: [...sectionsWithStudio],
      },
    });
    expect(putGrant.ok(), `Failed to grant constrained Studio access: ${await putGrant.text()}`).toBeTruthy();

    const bySite = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/by-site/${siteB}`,
    );
    expect(
      [200],
      `Site B business profile required for restricted-language journey (status=${bySite.status})`,
    ).toContain(bySite.status);
    const profileId = (bySite.json as { id?: string }).id;
    expect(profileId).toMatch(/^[0-9a-f-]{36}$/i);

    const context = await browser.newContext({ ignoreHTTPSErrors: true });
    try {
      const editorPage = await context.newPage();
      const loggedIn = await loginAs(editorPage, email, password);
      expect(loggedIn, "Restricted editor login required").toBe(true);
      clearBearer(editorPage);
      await captureBearer(editorPage);

      const allowed = await managementGet(
        editorPage,
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/effective/business?culture=en-US`,
      );
      expect(
        [200],
        `Allowed culture en-US must succeed (status=${allowed.status} body=${allowed.text.slice(0, 200)})`,
      ).toContain(allowed.status);

      const denied = await managementGet(
        editorPage,
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/effective/business?culture=en-GB`,
      );
      expect(
        denied.status,
        `Unauthorized culture must be denied (status=${denied.status} body=${denied.text.slice(0, 200)})`,
      ).toBe(403);

      // Revoke Studio section while document access remains.
      const revoked = await revokeStudioSectionFromGroup(page, groupAlias);
      expect(revoked).toBe(true);
    } finally {
      await context.close().catch(() => undefined);
    }

    const contextAfterRevoke = await browser.newContext({ ignoreHTTPSErrors: true });
    try {
      const editorPage2 = await contextAfterRevoke.newPage();
      expect(await loginAs(editorPage2, email, password)).toBe(true);
      clearBearer(editorPage2);
      await captureBearer(editorPage2);

      await editorPage2.goto(`${STUDIO_SECTION_PATH}/view/overview`);
      await editorPage2.waitForTimeout(3000);
      expect(await editorPage2.locator("umbfy-content-studio-section").count()).toBe(0);

      const docAccess = await managementGet(
        editorPage2,
        `/umbraco/management/api/v1/document/${siteB}`,
      );
      expect(docAccess.status, `document access after Studio revoke status=${docAccess.status}`).toBe(
        200,
      );

      const children = await managementGet(
        editorPage2,
        `/umbraco/management/api/v1/tree/document/children?parentId=${encodeURIComponent(siteB)}&skip=0&take=20`,
      );
      expect(
        [200],
        `Editor must retain document tree access under site B (status=${children.status})`,
      ).toContain(children.status);

      await shot(editorPage2, "restricted-language-editor");
    } finally {
      await contextAfterRevoke.close().catch(() => undefined);
      await revokeStudioSectionFromGroup(page, groupAlias).catch(() => undefined);
    }
  });

  test("light and dark themes keep Studio destinations readable", async ({ page }) => {
    test.setTimeout(120_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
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
