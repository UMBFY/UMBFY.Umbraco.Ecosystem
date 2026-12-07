import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { login } from "../helpers/backoffice";
import {
  assertLoadedPackageVersion,
  captureBearer,
  ensureWebsiteSelected,
  grantStudioSectionToGroup,
  loginAs,
  managementGet,
  restrictedEditorCredentials,
  revokeStudioSectionFromGroup,
  STUDIO_SECTION_PATH,
} from "../helpers/content-studio-journey";

/**
 * M4.1 Component Intelligence — signed-in Playwright acceptance.
 * Requires a running host with Content Studio 0.4.0 and schema fixtures.
 * No silent skips for missing mandatory fixtures.
 */

const EXPECTED_PACKAGE_VERSION = "0.4.0";

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m41");

async function shot(page: Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: false }).catch(() => undefined);
}

async function openComponentExplorer(page: Page): Promise<void> {
  await page.goto(`${STUDIO_SECTION_PATH}/view/component-explorer`);
  await expect(page.locator("umbfy-content-studio-section").first()).toBeVisible({ timeout: 60_000 });
  await expect(page.locator("umbfy-content-studio-component-explorer").first()).toBeVisible({
    timeout: 60_000,
  });
}

test.describe("Content Studio M4.1 Component Intelligence", () => {
  // Collaboration SignalR can block Playwright context teardown on this host.
  test.afterEach(async ({ page }) => {
    await page.goto("about:blank").catch(() => undefined);
  });

  test("loaded package is Content Studio 0.4.0 before journey work", async ({ page }) => {
    test.setTimeout(120_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
  });

  test("Component Explorer loads scoped and schema modes with readable labels", async ({ page }) => {
    test.setTimeout(180_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    const site = await ensureWebsiteSelected(page);
    expect(site).toMatch(/^[0-9a-f-]{36}$/i);

    await openComponentExplorer(page);
    await expect(page.locator('[data-testid="cs-component-explorer"]').first()).toBeVisible({
      timeout: 90_000,
    });
    await shot(page, "m41-explorer-scoped");

    // Scoped controls
    await expect(page.locator('[data-testid="cs-component-explorer-mode-scoped"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-component-explorer-doctype"]').first()).toBeVisible();

    // Switch to installation schema catalogue
    await page.locator('[data-testid="cs-component-explorer-mode-schema"]').first().click();
    await expect(page.locator('[data-testid="cs-component-explorer-list"]').first()).toBeVisible({
      timeout: 60_000,
    });
    const rows = page.locator('[data-testid="cs-component-row"]');
    await expect(rows.first()).toBeVisible({ timeout: 60_000 });
    await rows.first().click();
    await expect(page.locator('[data-testid="cs-component-explorer-detail"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-component-properties"]').first()).toBeVisible();
    // Must not show percentage confidence in purpose card
    await expect(page.locator('[data-testid="cs-component-explorer-detail"]')).not.toContainText(/%\)/);
    await expect(page.locator('[data-testid="cs-component-readiness-dimensions"]').first()).toBeVisible();
    await shot(page, "m41-explorer-schema-detail");
  });

  test("global and scoped catalogue APIs return fingerprints without content values", async ({ page }) => {
    test.setTimeout(120_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await captureBearer(page);
    const site = await ensureWebsiteSelected(page);

    const global = await managementGet(page, "/umbraco/management/api/v1/umbfy/content-studio/component-intelligence");
    expect(global.status, global.text).toBe(200);
    const catalogue = global.json as {
      schemaFingerprint?: string;
      documentTypes?: Array<{ properties?: Array<{ dataTypeKey?: string }> }>;
      elementTypes?: unknown[];
      scopeBoundary?: string;
    };
    expect(catalogue.schemaFingerprint, "schema fingerprint required").toBeTruthy();
    expect(catalogue.scopeBoundary ?? "").toMatch(/installation-wide-schema/i);
    expect((catalogue.documentTypes?.length ?? 0) + (catalogue.elementTypes?.length ?? 0)).toBeGreaterThan(0);
    const withDataType = catalogue.documentTypes?.flatMap((d) => d.properties ?? [])
      .find((p) => p.dataTypeKey && p.dataTypeKey !== "00000000-0000-0000-0000-000000000000");
    expect(withDataType?.dataTypeKey, "properties must preserve DataTypeKey").toBeTruthy();

    const docTypeKey = (catalogue.documentTypes?.[0] as { key?: string } | undefined)?.key;
    expect(docTypeKey).toBeTruthy();
    const scoped = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${site}&culture=en-US&targetDocumentTypeKey=${docTypeKey}`,
    );
    expect(scoped.status, scoped.text).toBe(200);
    const scopedBody = scoped.json as {
      schemaFingerprint?: string;
      siteRootKey?: string;
      compositionProperties?: Array<{ dataTypeKey?: string; allowedBlockContentTypeKeys?: string[] }>;
      allowedComponents?: unknown[];
    };
    expect(scopedBody.schemaFingerprint).toBe(catalogue.schemaFingerprint);
    expect(scopedBody.siteRootKey?.toLowerCase()).toBe(site.toLowerCase());
    // No content property values in scoped payload
    expect(JSON.stringify(scopedBody)).not.toMatch(/"propertyValues"/i);
    await shot(page, "m41-api-scoped-ok");
  });

  test("restricted editor is denied Browse on unauthorized website for scoped catalogue", async ({
    page,
    browser,
  }) => {
    test.setTimeout(180_000);
    const { email, password, groupAlias } = restrictedEditorCredentials();
    expect(email, "restricted editor fixture required").toBeTruthy();
    expect(password, "restricted editor password required").toBeTruthy();
    const siteA = (process.env.CS_PILOT_SITE_ROOT || "").trim();
    const siteB = (process.env.CS_PILOT_SITE_ROOT_B || "").trim();
    expect(siteA, "CS_PILOT_SITE_ROOT fixture required").toMatch(/^[0-9a-f-]{36}$/i);
    expect(siteB, "CS_PILOT_SITE_ROOT_B fixture required").toMatch(/^[0-9a-f-]{36}$/i);

    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await captureBearer(page);
    // Ensure Studio section is available so Management API policy is not confused with missing section UX.
    expect(await grantStudioSectionToGroup(page, groupAlias)).toBe(true);

    try {
      const context = await browser.newContext({ ignoreHTTPSErrors: true });
      const editorPage = await context.newPage();
      expect(await loginAs(editorPage, email, password)).toBe(true);
      await captureBearer(editorPage);

      // Restricted editor start-node is site B; site A Browse must be denied.
      const scoped = await managementGet(
        editorPage,
        `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${siteA}&culture=en-US`,
      );
      expect([401, 403], `scoped catalogue must deny unauthorized site Browse (status=${scoped.status})`).toContain(
        scoped.status,
      );
      await shot(editorPage, "m41-restricted-site-denied");
      await context.close();
    } finally {
      await revokeStudioSectionFromGroup(page, groupAlias).catch(() => undefined);
    }
  });

  test("UI scope switching cancels stale responses", async ({ page }) => {
    test.setTimeout(180_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await ensureWebsiteSelected(page);
    await openComponentExplorer(page);

    await page.locator('[data-testid="cs-component-explorer-mode-schema"]').first().click();
    await page.locator('[data-testid="cs-component-explorer-mode-scoped"]').first().click();
    await page.locator('[data-testid="cs-component-explorer-mode-schema"]').first().click();
    await expect(page.locator('[data-testid="cs-component-explorer"]').first()).toBeVisible({
      timeout: 60_000,
    });
    // Final mode should settle without error banner for admin.
    await expect(page.locator('[data-testid="cs-component-explorer-error"]')).toHaveCount(0);
    await shot(page, "m41-scope-switch");
  });
});
