import { test, expect, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { login } from "../helpers/backoffice";
import {
  assertLoadedPackageVersion,
  captureBearer,
  clearBearer,
  ensureWebsiteSelected,
  grantStudioSectionToGroup,
  loginAs,
  managementGet,
  managementPut,
  requireMultipleCultureFixtures,
  restrictedEditorCredentials,
  revokeStudioSectionFromGroup,
  STUDIO_SECTION_PATH,
} from "../helpers/content-studio-journey";

/**
 * M4.1 Component Intelligence — signed-in Playwright acceptance.
 * Requires a running host with Content Studio 0.4.1 and schema fixtures
 * (UMBFY Starter Kit + unrelated ACME CI custom schema).
 * No silent skips for missing mandatory fixtures.
 */

const EXPECTED_PACKAGE_VERSION = "0.4.1";
const CUSTOM_DOC_ALIAS = "acmeCiLanding";
const CUSTOM_TILE_ALIAS = "acmeCiTile";
const CUSTOM_BANNER_ALIAS = "acmeCiBanner";
const CUSTOM_CONTAINER_ALIAS = "acmeCiContainer";

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m41");

async function shot(page: Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: false }).catch(() => undefined);
}

/** Evidence page for API denials — UI shells alone often look blank or show unrelated nav. */
async function shotDenial(
  page: Page,
  name: string,
  status: number,
  body: string,
  requestPath: string,
): Promise<void> {
  const safeBody = (body || "(empty)").slice(0, 2_000).replace(/</g, "&lt;");
  await page.setContent(`<!DOCTYPE html><html><head><meta charset="utf-8"><title>${name}</title></head>
<body style="margin:0;font:16px/1.45 ui-sans-serif,system-ui,sans-serif;background:#f7f7f5;color:#1a1a1a">
  <main style="max-width:720px;margin:32px auto;padding:24px;background:#fff;border:1px solid #ddd">
    <h1 style="margin:0 0 12px;font-size:22px">Scoped Component Intelligence denial</h1>
    <p data-testid="cs-m41-denial-status" style="font-size:28px;font-weight:700;margin:8px 0">HTTP ${status}</p>
    <p style="margin:8px 0;color:#444"><code>${requestPath.replace(/</g, "&lt;")}</code></p>
    <pre data-testid="cs-m41-denial-body" style="white-space:pre-wrap;background:#f0f0ec;padding:12px;border-radius:4px">${safeBody}</pre>
  </main>
</body></html>`);
  await expect(page.locator('[data-testid="cs-m41-denial-status"]')).toContainText(String(status));
  await shot(page, name);
}

async function openComponentExplorer(page: Page): Promise<void> {
  await page.goto(`${STUDIO_SECTION_PATH}/view/component-explorer`);
  await expect(page.locator("umbfy-content-studio-section").first()).toBeVisible({ timeout: 60_000 });
  await expect(page.locator("umbfy-content-studio-component-explorer").first()).toBeVisible({
    timeout: 60_000,
  });
}

type Catalogue = {
  schemaFingerprint?: string;
  scopeBoundary?: string;
  documentTypes?: Array<{
    key?: string;
    alias?: string;
    properties?: Array<{
      key?: string;
      alias?: string;
      dataTypeKey?: string;
      propertyEditorAlias?: string;
      kind?: string;
      configurationFingerprint?: string | null;
      mandatory?: boolean;
      supported?: boolean;
    }>;
  }>;
  elementTypes?: Array<{
    key?: string;
    alias?: string;
    purpose?: { matchStrength?: string; displayName?: string; confidence?: number };
    readiness?: {
      overall?: string;
      mandatoryProperties?: string;
      settings?: string;
      nestedComposition?: string;
      placementCompatibility?: string;
      blocksAutomaticComposition?: boolean;
      reasons?: string[];
      requiredEditorActions?: string[];
    };
    placement?: Array<{
      dataTypeKey?: string;
      allowAtRoot?: boolean;
      acceptedAreas?: Array<{ areaKey?: string; alias?: string; acceptance?: string }>;
      areaAliases?: string[];
      readiness?: { overall?: string; settings?: string };
      settingsElementTypeKey?: string | null;
    }>;
    dependencies?: Array<{ alias?: string; cycleDetected?: boolean; relationKind?: string }>;
    settingsElementTypeKey?: string | null;
    properties?: Array<{ alias?: string; mandatory?: boolean; supported?: boolean; kind?: string }>;
  }>;
  blockEditors?: Array<{
    dataTypeKey?: string;
    configurationFingerprint?: string;
    blocks?: Array<{
      contentElementTypeKey?: string;
      contentElementTypeAlias?: string;
      settingsElementTypeKey?: string | null;
      areas?: Array<{ key?: string; alias?: string; allowanceKind?: string }>;
      readiness?: { overall?: string; settings?: string };
    }>;
  }>;
};

async function loadCatalogue(page: Page): Promise<Catalogue> {
  const global = await managementGet(
    page,
    "/umbraco/management/api/v1/umbfy/content-studio/component-intelligence",
  );
  expect(global.status, global.text).toBe(200);
  return global.json as Catalogue;
}

test.describe("Content Studio M4.1 Component Intelligence", () => {
  // Long signed-in journeys need headroom beyond the default 180s.
  test.describe.configure({ timeout: 300_000 });

  test.afterEach(async ({ page }) => {
    // Leave the backoffice (and SignalR hubs) before the context fixture tears down.
    // Do not context.close() here — that races Playwright's retain-on-failure tracing.
    await page.goto("about:blank", { waitUntil: "commit", timeout: 5_000 }).catch(() => undefined);
    await page.close().catch(() => undefined);
  });

  test("loaded package is Content Studio 0.4.1 before journey work", async ({ page }) => {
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

    await expect(page.locator('[data-testid="cs-component-explorer-mode-scoped"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-component-explorer-doctype"]').first()).toBeVisible();

    await page.locator('[data-testid="cs-component-explorer-mode-schema"]').first().click();
    await expect(page.locator('[data-testid="cs-component-explorer-list"]').first()).toBeVisible({
      timeout: 60_000,
    });
    const rows = page.locator('[data-testid="cs-component-row"]');
    await expect(rows.first()).toBeVisible({ timeout: 60_000 });
    await rows.first().click();
    await expect(page.locator('[data-testid="cs-component-explorer-detail"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-component-properties"]').first()).toBeVisible();
    await expect(page.locator('[data-testid="cs-component-explorer-detail"]')).not.toContainText(/%\)/);
    await page.locator('[data-testid="cs-component-more"]').first().click();
    await expect(page.locator('[data-testid="cs-component-readiness-dimensions"]').first()).toBeVisible();
    await shot(page, "m41-explorer-schema-detail");
  });

  test("global and scoped catalogue APIs preserve DataType relationships without content values", async ({
    page,
  }) => {
    test.setTimeout(120_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await captureBearer(page);
    const site = await ensureWebsiteSelected(page);

    const catalogue = await loadCatalogue(page);
    expect(catalogue.schemaFingerprint, "schema fingerprint required").toBeTruthy();
    expect(catalogue.scopeBoundary ?? "").toMatch(/installation-wide-schema/i);
    expect((catalogue.documentTypes?.length ?? 0) + (catalogue.elementTypes?.length ?? 0)).toBeGreaterThan(0);
    const withDataType = catalogue.documentTypes
      ?.flatMap((d) => d.properties ?? [])
      .find((p) => p.dataTypeKey && p.dataTypeKey !== "00000000-0000-0000-0000-000000000000");
    expect(withDataType?.dataTypeKey, "properties must preserve DataTypeKey").toBeTruthy();

    const docTypeKey = catalogue.documentTypes?.[0]?.key;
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
    };
    expect(scopedBody.schemaFingerprint).toBe(catalogue.schemaFingerprint);
    expect(scopedBody.siteRootKey?.toLowerCase()).toBe(site.toLowerCase());
    expect(JSON.stringify(scopedBody)).not.toMatch(/"propertyValues"/i);
    await shot(page, "m41-api-scoped-ok");
  });

  test("custom ACME schema isolates multiple Block Grids and shared component Data Types", async ({
    page,
  }) => {
    test.setTimeout(180_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await captureBearer(page);
    const site = await ensureWebsiteSelected(page);
    const catalogue = await loadCatalogue(page);

    const landing = catalogue.documentTypes?.find((d) => d.alias === CUSTOM_DOC_ALIAS);
    expect(landing, `Unrelated custom schema fixture ${CUSTOM_DOC_ALIAS} required`).toBeTruthy();
    const grids = (landing!.properties ?? []).filter((p) =>
      /blockgrid/i.test(`${p.propertyEditorAlias || ""} ${p.kind || ""}`),
    );
    expect(grids.length, "acmeCiLanding must expose multiple Block Grid properties").toBeGreaterThanOrEqual(2);
    expect(grids[0]!.dataTypeKey).not.toBe(grids[1]!.dataTypeKey);
    expect(grids[0]!.configurationFingerprint, "main grid fingerprint required").toBeTruthy();
    expect(grids[1]!.configurationFingerprint, "promo grid fingerprint required").toBeTruthy();
    expect(grids[0]!.configurationFingerprint).not.toBe(grids[1]!.configurationFingerprint);

    const tile = catalogue.elementTypes?.find((e) => e.alias === CUSTOM_TILE_ALIAS);
    const banner = catalogue.elementTypes?.find((e) => e.alias === CUSTOM_BANNER_ALIAS);
    const container = catalogue.elementTypes?.find((e) => e.alias === CUSTOM_CONTAINER_ALIAS);
    expect(tile, CUSTOM_TILE_ALIAS).toBeTruthy();
    expect(banner, CUSTOM_BANNER_ALIAS).toBeTruthy();
    expect(container, CUSTOM_CONTAINER_ALIAS).toBeTruthy();

    const tileDts = new Set((tile!.placement ?? []).map((p) => p.dataTypeKey).filter(Boolean));
    expect(tileDts.size, "same tile component must appear under multiple Data Types").toBeGreaterThanOrEqual(2);

    const gridAKey = grids.find((g) => g.alias === "mainGrid")?.dataTypeKey;
    const gridBKey = grids.find((g) => g.alias === "promoGrid")?.dataTypeKey;
    expect(gridAKey && gridBKey).toBeTruthy();
    const editorA = catalogue.blockEditors?.find((e) => e.dataTypeKey === gridAKey);
    const editorB = catalogue.blockEditors?.find((e) => e.dataTypeKey === gridBKey);
    const aliasesA = new Set((editorA?.blocks ?? []).map((b) => b.contentElementTypeAlias));
    const aliasesB = new Set((editorB?.blocks ?? []).map((b) => b.contentElementTypeAlias));
    expect(aliasesA.has(CUSTOM_CONTAINER_ALIAS)).toBeTruthy();
    expect(aliasesB.has(CUSTOM_CONTAINER_ALIAS)).toBeFalsy();
    expect(aliasesB.has(CUSTOM_BANNER_ALIAS)).toBeTruthy();

    // Nested container + settings + area allowances
    const containerBlock = (editorA?.blocks ?? []).find((b) => b.contentElementTypeAlias === CUSTOM_CONTAINER_ALIAS);
    expect(containerBlock?.settingsElementTypeKey, "container settings element required").toBeTruthy();
    const areas = containerBlock?.areas ?? [];
    expect(areas.some((a) => a.allowanceKind === "open")).toBeTruthy();
    expect(areas.some((a) => a.allowanceKind === "restricted")).toBeTruthy();

    const tileAreas = (tile!.placement ?? [])
      .filter((p) => p.dataTypeKey === gridAKey)
      .flatMap((p) => p.acceptedAreas ?? []);
    expect(tileAreas.some((a) => /allowed/i.test(a.acceptance ?? ""))).toBeTruthy();
    // Banner is root-only on grid A; must not list restricted tile-only area as Allowed via alias alone.
    const bannerAreas = (banner!.placement ?? [])
      .filter((p) => p.dataTypeKey === gridAKey)
      .flatMap((p) => p.acceptedAreas ?? []);
    expect(bannerAreas.every((a) => !/allowed/i.test(a.acceptance ?? "") || a.alias !== "tileOnly")).toBeTruthy();

    // Mandatory unsupported property readiness
    expect(banner!.properties?.some((p) => p.alias === "legacyWidget" && p.mandatory && p.supported === false)).toBeTruthy();
    expect(banner!.readiness?.overall).not.toMatch(/^ready$/i);
    expect(banner!.readiness?.blocksAutomaticComposition).toBeTruthy();
    expect((banner!.readiness?.reasons ?? []).length).toBeGreaterThan(0);

    // Purpose categories without relying on UI %
    expect(banner!.purpose?.matchStrength).toMatch(/strong-match|possible-match|ambiguous|unclassified/i);

    // Container has no nested Block Grid property; settings bind via block registration, not Walk().
    expect(containerBlock?.settingsElementTypeKey, "container settings element required").toBeTruthy();
    expect(
      (container!.placement ?? []).some((p) => p.dataTypeKey === gridAKey && !!p.settingsElementTypeKey),
      "container placement on main grid must retain settingsElementTypeKey",
    ).toBeTruthy();

    // Same tile element: registration readiness differs across Data Types (soft vs hard settings).
    const tilePlacementA = (tile!.placement ?? []).find((p) => p.dataTypeKey === gridAKey);
    const tilePlacementB = (tile!.placement ?? []).find((p) => p.dataTypeKey === gridBKey);
    expect(tilePlacementA, "tile placement on main grid").toBeTruthy();
    expect(tilePlacementB, "tile placement on promo grid").toBeTruthy();
    const tileBlockA = (editorA?.blocks ?? []).find((b) => b.contentElementTypeAlias === CUSTOM_TILE_ALIAS);
    const tileBlockB = (editorB?.blocks ?? []).find((b) => b.contentElementTypeAlias === CUSTOM_TILE_ALIAS);
    expect(tileBlockB?.settingsElementTypeKey, "promo grid tile must bind hard settings").toBeTruthy();
    expect(tileBlockA?.settingsElementTypeKey ?? null).not.toBe(tileBlockB?.settingsElementTypeKey);
    expect(tilePlacementB?.readiness?.overall, "promo registration readiness required").toMatch(/not-?ready/i);
    expect(tileBlockB?.readiness?.overall ?? tilePlacementB?.readiness?.overall ?? "").toMatch(/not-?ready/i);

    const scopedMain = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${site}&culture=en-US&targetDocumentTypeKey=${landing!.key}&targetPropertyTypeKey=${grids[0]!.key}`,
    );
    expect(scopedMain.status, scopedMain.text).toBe(200);
    const scopedMainBody = scopedMain.json as {
      compositionProperties?: Array<{
        propertyAlias?: string;
        dataTypeKey?: string;
        allowedBlockContentTypeKeys?: string[];
        configurationFingerprint?: string;
      }>;
      allowedComponents?: Array<{
        alias?: string;
        generationReadiness?: string;
        readiness?: { overall?: string; settings?: string };
        placement?: Array<{ dataTypeKey?: string; readiness?: { overall?: string } }>;
      }>;
    };
    expect(scopedMainBody.compositionProperties?.length).toBe(1);
    expect(scopedMainBody.compositionProperties?.[0]?.dataTypeKey).toBe(grids[0]!.dataTypeKey);
    const allowed = new Set((scopedMainBody.allowedComponents ?? []).map((c) => c.alias));
    expect(allowed.has(CUSTOM_CONTAINER_ALIAS)).toBeTruthy();
    expect(scopedMainBody.compositionProperties?.[0]?.configurationFingerprint).toBe(grids[0]!.configurationFingerprint);
    const scopedTileMain = scopedMainBody.allowedComponents?.find((c) => c.alias === CUSTOM_TILE_ALIAS);
    expect(scopedTileMain?.generationReadiness ?? "").not.toMatch(/^not-?ready$/i);

    const scopedPromo = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${site}&culture=en-US&targetDocumentTypeKey=${landing!.key}&targetPropertyTypeKey=${grids[1]!.key}`,
    );
    expect(scopedPromo.status, scopedPromo.text).toBe(200);
    const scopedPromoBody = scopedPromo.json as {
      allowedComponents?: Array<{ alias?: string; generationReadiness?: string; readiness?: { settings?: string } }>;
    };
    const scopedTilePromo = scopedPromoBody.allowedComponents?.find((c) => c.alias === CUSTOM_TILE_ALIAS);
    expect(scopedTilePromo?.generationReadiness ?? "").toMatch(/not-?ready/i);
    expect(scopedTilePromo?.readiness?.settings ?? "").toMatch(/not-?ready/i);

    const unknownTarget = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${site}&culture=en-US&targetDocumentTypeKey=ffffffff-ffff-ffff-ffff-ffffffffffff`,
    );
    expect([400, 404], `unknown target document type must fail (status=${unknownTarget.status})`).toContain(
      unknownTarget.status,
    );

    // Parent/child eligibility: ACME landing is not an allowed child of itself as a parent page type.
    const siteDoc = await managementGet(page, `/umbraco/management/api/v1/document/${site}`);
    expect(siteDoc.status, siteDoc.text).toBe(200);
    const siteDocType = (siteDoc.json as { documentType?: { id?: string } })?.documentType?.id;
    expect(siteDocType, "site root document type required").toMatch(/^[0-9a-f-]{36}$/i);
    const prohibited = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${site}&culture=en-US&parentDocumentKey=${site}&targetDocumentTypeKey=${landing!.key}`,
    );
    // Either rejected as not-allowed-child, or accepted only when the site root actually allows ACME landing.
    if (prohibited.status === 200) {
      const allowed = ((prohibited.json as { allowedChildDocumentTypes?: Array<{ key?: string }> })
        .allowedChildDocumentTypes ?? []).some((c) => c.key?.toLowerCase() === landing!.key!.toLowerCase());
      expect(allowed, "200 only when ACME landing is an allowed child of the site root").toBeTruthy();
    } else {
      expect([400, 404], `prohibited parent/child must fail (status=${prohibited.status})`).toContain(
        prohibited.status,
      );
      expect(prohibited.text).toMatch(/allowed child|not found|parent/i);
    }

    // Malformed area allowance must not become Open (runtime mutation + restore).
    const containerBlockIdx = (editorA?.blocks ?? []).findIndex((b) => b.contentElementTypeAlias === CUSTOM_CONTAINER_ALIAS);
    expect(containerBlockIdx).toBeGreaterThanOrEqual(0);
    const dtBefore = await managementGet(page, `/umbraco/management/api/v1/data-type/${gridAKey}`);
    expect(dtBefore.status, dtBefore.text).toBe(200);
    const dtBody = structuredClone(dtBefore.json) as {
      name?: string;
      editorAlias?: string;
      editorUiAlias?: string;
      values?: Array<{ alias?: string; value?: unknown }>;
    };
    const malformedValues = [...(dtBody.values ?? [])];
    const malformedBlocksIdx = malformedValues.findIndex((v) => v.alias === "blocks");
    expect(malformedBlocksIdx).toBeGreaterThanOrEqual(0);
    const malformedBlocks = structuredClone(malformedValues[malformedBlocksIdx]!.value) as Array<
      Record<string, unknown>
    >;
    const mutableAreas = structuredClone(
      (malformedBlocks[containerBlockIdx]!.areas ?? []) as Array<Record<string, unknown>>,
    );
    const openAreaIdx = mutableAreas.findIndex(
      (a) => Array.isArray(a.specifiedAllowance) && a.specifiedAllowance.length === 0,
    );
    expect(openAreaIdx, "open area fixture required for malformed mutation").toBeGreaterThanOrEqual(0);
    const restoredArea = structuredClone(mutableAreas[openAreaIdx]!);
    mutableAreas[openAreaIdx] = {
      ...mutableAreas[openAreaIdx],
      specifiedAllowance: [{ elementTypeKey: "not-a-uuid" }],
    };
    malformedBlocks[containerBlockIdx] = { ...malformedBlocks[containerBlockIdx], areas: mutableAreas };
    malformedValues[malformedBlocksIdx] = { ...malformedValues[malformedBlocksIdx], value: malformedBlocks };
    const putMalformed = await managementPut(page, `/umbraco/management/api/v1/data-type/${gridAKey}`, {
      ...dtBody,
      values: malformedValues,
    });
    expect(putMalformed.status, putMalformed.text).toBe(200);
    let malformedSeen = false;
    for (let i = 0; i < 20; i++) {
      await page.waitForTimeout(400);
      const after = await loadCatalogue(page);
      const ed = after.blockEditors?.find((e) => e.dataTypeKey === gridAKey);
      const block = (ed?.blocks ?? []).find((b) => b.contentElementTypeAlias === CUSTOM_CONTAINER_ALIAS);
      const kind = (block?.areas ?? []).find((a) => a.alias === (restoredArea.alias as string | undefined))
        ?.allowanceKind;
      if (kind && /unknown/i.test(kind)) {
        malformedSeen = true;
        break;
      }
    }
    expect(malformedSeen, "malformed specifiedAllowance must classify as Unknown").toBeTruthy();
    // Restore open allowance for later fingerprint tests.
    mutableAreas[openAreaIdx] = restoredArea;
    malformedBlocks[containerBlockIdx] = { ...malformedBlocks[containerBlockIdx], areas: mutableAreas };
    malformedValues[malformedBlocksIdx] = { ...malformedValues[malformedBlocksIdx], value: malformedBlocks };
    const putRestore = await managementPut(page, `/umbraco/management/api/v1/data-type/${gridAKey}`, {
      ...dtBody,
      values: malformedValues,
    });
    expect(putRestore.status, putRestore.text).toBe(200);

    await shot(page, "m41-custom-schema-multi-grid");
  });

  test("Component Explorer initial scoped load selects default document type without mode switching", async ({
    page,
  }) => {
    test.setTimeout(180_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await ensureWebsiteSelected(page);
    await openComponentExplorer(page);
    await expect(page.locator('[data-testid="cs-component-explorer-mode-scoped"]').first()).toBeVisible();
    const docSelect = page.locator('[data-testid="cs-component-explorer-doctype"]').first();
    await expect(docSelect).toBeVisible({ timeout: 60_000 });
    await expect(docSelect).not.toHaveValue("");
    await expect(page.locator('[data-testid="cs-component-explorer-list"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await expect(page.locator('[data-testid="cs-component-row"]').first()).toBeVisible({ timeout: 60_000 });
    await shot(page, "m41-explorer-initial-scoped");
  });

  test("schema modification refreshes catalogue fingerprint", async ({ page }) => {
    test.setTimeout(180_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await captureBearer(page);
    const before = await loadCatalogue(page);
    const landing = before.documentTypes?.find((d) => d.alias === CUSTOM_DOC_ALIAS);
    expect(landing, CUSTOM_DOC_ALIAS).toBeTruthy();
    const mainGrid = (landing!.properties ?? []).find((p) => p.alias === "mainGrid");
    expect(mainGrid?.dataTypeKey).toBeTruthy();
    const beforeFp = mainGrid!.configurationFingerprint;
    expect(beforeFp, "configuration fingerprint required before mutation").toBeTruthy();

    const dt = await managementGet(page, `/umbraco/management/api/v1/data-type/${mainGrid!.dataTypeKey}`);
    expect(dt.status, dt.text).toBe(200);
    const body = dt.json as {
      name?: string;
      editorAlias?: string;
      editorUiAlias?: string;
      values?: Array<{ alias?: string; value?: unknown }>;
    };
    const values = [...(body.values ?? [])];
    const blocksIdx = values.findIndex((v) => v.alias === "blocks");
    expect(blocksIdx, "Block Grid blocks configuration required").toBeGreaterThanOrEqual(0);
    const blocks = structuredClone(values[blocksIdx]!.value) as Array<Record<string, unknown>>;
    expect(blocks.length).toBeGreaterThan(0);
    // Mutate a discoverable configuration field (label) so UpdateDate + config fingerprint change.
    blocks[0] = { ...blocks[0], label: `${String(blocks[0].label || "Container")} #${Date.now()}` };
    values[blocksIdx] = { ...values[blocksIdx], value: blocks };

    const put = await managementPut(page, `/umbraco/management/api/v1/data-type/${mainGrid!.dataTypeKey}`, {
      ...body,
      values,
    });
    expect(put.status, put.text).toBe(200);

    // Schema discovery invalidates on DataTypeSaved; poll briefly for the new fingerprint.
    let after: Catalogue | null = null;
    for (let i = 0; i < 20; i++) {
      await page.waitForTimeout(500);
      after = await loadCatalogue(page);
      if (after.schemaFingerprint && after.schemaFingerprint !== before.schemaFingerprint) break;
    }
    expect(after?.schemaFingerprint, "schema fingerprint must change after Data Type modification").not.toBe(
      before.schemaFingerprint,
    );
    const afterLanding = after!.documentTypes?.find((d) => d.alias === CUSTOM_DOC_ALIAS);
    const afterGrid = (afterLanding?.properties ?? []).find((p) => p.alias === "mainGrid");
    expect(afterGrid?.configurationFingerprint, "configuration fingerprint must change").not.toBe(beforeFp);
    await shot(page, "m41-schema-fingerprint-refresh");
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
    expect(await grantStudioSectionToGroup(page, groupAlias)).toBe(true);

    try {
      const context = await browser.newContext({
        ignoreHTTPSErrors: true,
        baseURL: process.env.UMBFY_CI_BASE_URL,
      });
      const editorPage = await context.newPage();
      expect(await loginAs(editorPage, email, password)).toBe(true);
      await captureBearer(editorPage);

      const scoped = await managementGet(
        editorPage,
        `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${siteA}&culture=en-US`,
      );
      expect([401, 403], `scoped catalogue must deny unauthorized site Browse (status=${scoped.status})`).toContain(
        scoped.status,
      );
      await shotDenial(
        editorPage,
        "m41-restricted-site-denied",
        scoped.status,
        scoped.text,
        `GET .../component-intelligence/scoped?siteRootKey=${siteA}&culture=en-US`,
      );
      await context.close();
    } finally {
      await revokeStudioSectionFromGroup(page, groupAlias).catch(() => undefined);
    }
  });

  test("restricted-language editor is denied unauthorized culture on scoped catalogue", async ({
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

    const list = await managementGet(page, "/umbraco/management/api/v1/user-group?skip=0&take=100");
    expect(list.status, list.text).toBe(200);
    const payload = list.json as { items?: Array<{ id?: string; alias?: string }> };
    const group = payload.items?.find((g) => g.alias === groupAlias);
    expect(group?.id, `Restricted editor group ${groupAlias} required`).toBeTruthy();
    const detail = await managementGet(page, `/umbraco/management/api/v1/user-group/${group!.id}`);
    expect(detail.status, detail.text).toBe(200);
    const body = detail.json as {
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
    const putGrant = await managementPut(page, `/umbraco/management/api/v1/user-group/${group!.id}`, {
      ...body,
      languages: ["en-US"],
      hasAccessToAllLanguages: false,
      sections: [...sectionsWithStudio],
    });
    expect(putGrant.status, `Failed to grant constrained Studio access: ${putGrant.text}`).toBe(200);

    const context = await browser.newContext({
      ignoreHTTPSErrors: true,
      baseURL: process.env.UMBFY_CI_BASE_URL,
    });
    try {
      const editorPage = await context.newPage();
      expect(await loginAs(editorPage, email, password)).toBe(true);
      clearBearer(editorPage);
      await captureBearer(editorPage);

      const allowed = await managementGet(
        editorPage,
        `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${siteB}&culture=en-US`,
      );
      expect([200], `Allowed culture en-US must succeed (status=${allowed.status})`).toContain(allowed.status);

      const denied = await managementGet(
        editorPage,
        `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${siteB}&culture=en-GB`,
      );
      expect(denied.status, `Unauthorized culture must be denied (status=${denied.status})`).toBe(403);
      await shotDenial(
        editorPage,
        "m41-restricted-culture-denied",
        denied.status,
        denied.text,
        `GET .../component-intelligence/scoped?siteRootKey=${siteB}&culture=en-GB`,
      );
    } finally {
      await context.close().catch(() => undefined);
      await revokeStudioSectionFromGroup(page, groupAlias).catch(() => undefined);
    }
  });

  test("nested siteRootKey is rejected as website-root validation failure", async ({ page }) => {
    test.setTimeout(120_000);
    await login(page);
    await assertLoadedPackageVersion(page, EXPECTED_PACKAGE_VERSION);
    await captureBearer(page);
    const nestedDoc = (process.env.CS_PILOT_DOC_KEY || process.env.UMBFY_CI_DOCUMENT_KEY || "").trim();
    expect(nestedDoc, "nested document fixture required").toMatch(/^[0-9a-f-]{36}$/i);

    const scoped = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/component-intelligence/scoped?siteRootKey=${nestedDoc}&culture=en-US`,
    );
    expect([400, 403], `nested siteRootKey must not authorize scoped catalogue (status=${scoped.status})`).toContain(
      scoped.status,
    );
    await shotDenial(
      page,
      "m41-nested-site-root-rejected",
      scoped.status,
      scoped.text,
      `GET .../component-intelligence/scoped?siteRootKey=${nestedDoc}&culture=en-US`,
    );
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
    await expect(page.locator('[data-testid="cs-component-explorer-error"]')).toHaveCount(0);
    await shot(page, "m41-scope-switch");
  });
});
