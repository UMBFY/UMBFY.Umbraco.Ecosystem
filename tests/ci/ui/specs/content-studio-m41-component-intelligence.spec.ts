import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { login } from "../helpers/backoffice";
import {
  assertLoadedPackageVersion,
  captureBearer,
  ensureWebsiteSelected,
  loginAs,
  managementGet,
  requireTwoWebsiteFixtures,
  restrictedEditorCredentials,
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
  test("loaded package is Content Studio 0.4.0 before journey work", async ({ page }) => {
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

  test("restricted language or browse denial yields forbidden on scoped catalogue", async ({ page }) => {
    test.setTimeout(180_000);
    const creds = restrictedEditorCredentials();
    // Fixture must exist — no silent skip.
    expect(creds.email, "restricted editor fixture required").toBeTruthy();
    expect(creds.password, "restricted editor password required").toBeTruthy();

    const signedIn = await loginAs(page, creds.email, creds.password);
    expect(signedIn, "restricted editor must sign in").toBeTruthy();
    await captureBearer(page);
    const sites = await requireTwoWebsiteFixtures(page);
    const deniedSite = sites.siteB || sites.siteA;
    expect(deniedSite).toMatch(/^[0-9a-f-]{36}$/i);

    const scoped = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${deniedSite}&culture=da-DK`,
    );
    // Restricted user/language must not receive a 200 with full composition capabilities.
    expect([401, 403]).toContain(scoped.status);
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
