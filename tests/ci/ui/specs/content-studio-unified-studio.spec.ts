import { expect, test } from "@playwright/test";
import { login } from "../helpers/backoffice.js";
import { openAiStudio } from "../helpers/content-studio.js";
import {
  expectOverviewReady,
  expectStudioNavVisible,
  openStudioSection,
  selectStudioCulture,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
  toggleTheme,
} from "../helpers/content-studio-studio.js";
import path from "node:path";
import fs from "node:fs";

/**
 * M3.10.1 Unified Studio foundation — signed-in Playwright against disposable pilot host.
 * Set UMBFY_CI_BASE_URL + admin credentials. Optional: UMBFY_CI_DOCUMENT_KEY, UMBFY_CI_EVIDENCE.
 */

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m3101");

async function shot(page: import("@playwright/test").Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({
    path: path.join(evidenceRoot, `${name}.png`),
    fullPage: true,
  });
}

async function discoverDocumentKey(page: import("@playwright/test").Page): Promise<string> {
  if (process.env.UMBFY_CI_DOCUMENT_KEY) return process.env.UMBFY_CI_DOCUMENT_KEY;

  let bearer = "";
  const onRequest = (req: import("@playwright/test").Request) => {
    const auth = req.headers()["authorization"];
    if (auth?.startsWith("Bearer ")) bearer = auth.slice(7);
  };
  page.on("request", onRequest);
  await page.goto("/umbraco/section/content");
  await page.waitForTimeout(2500);
  page.off("request", onRequest);

  if (!bearer) {
    // M3.9.6 Development page on the reused pilot DB (when present).
    return "c035745c-ca60-4507-9c8a-8a7e7fcb6268";
  }

  return page.evaluate(async (token) => {
    const roots = await fetch("/umbraco/management/api/v1/tree/document/root?skip=0&take=10", {
      headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
    });
    if (!roots.ok) return "c035745c-ca60-4507-9c8a-8a7e7fcb6268";
    const rootJson = (await roots.json()) as { items?: Array<{ id?: string; hasChildren?: boolean }> };
    const root = rootJson.items?.find((i) => i.hasChildren) ?? rootJson.items?.[0];
    if (!root?.id) return "c035745c-ca60-4507-9c8a-8a7e7fcb6268";
    const children = await fetch(
      `/umbraco/management/api/v1/tree/document/children?parentId=${root.id}&skip=0&take=20`,
      { headers: { Authorization: `Bearer ${token}`, Accept: "application/json" } },
    );
    if (!children.ok) return root.id;
    const childJson = (await children.json()) as { items?: Array<{ id?: string }> };
    return (
      childJson.items?.find((i) => i.id && i.id !== root.id)?.id ??
      childJson.items?.[0]?.id ??
      root.id
    );
  }, bearer);
}

test.describe("Content Studio M3.10.1 Unified Studio", () => {
  test.beforeEach(async ({ page }) => {
    await login(page);
  });

  test("section visibility, overview, navigation, deep link, history, website/culture, themes", async ({
    page,
  }) => {
    test.setTimeout(240_000);

    await openStudioSection(page, "overview");
    await expectStudioNavVisible(page);
    await expectOverviewReady(page);
    // Website labels must not be raw GUID stubs.
    const websiteSelect = page.locator('[data-testid="cs-studio-website"]').first();
    await expect(websiteSelect).toBeVisible({ timeout: 60_000 });
    const firstLabel = ((await websiteSelect.locator("option").first().textContent()) ?? "").trim();
    expect(firstLabel.length).toBeGreaterThan(0);
    expect(firstLabel).not.toMatch(/^[0-9a-f-]{8,36}$/i);
    await shot(page, "01-studio-overview-light");

    const selectedSite = await selectStudioWebsite(page, process.env.UMBFY_CI_SITE_HINT ?? "UMBFY");
    expect(selectedSite).toBeTruthy();
    await page.waitForTimeout(1500);
    await shot(page, "02-studio-website-selected");

    await selectStudioCulture(page, process.env.UMBFY_CI_CULTURE ?? "en-US");
    await shot(page, "03-studio-culture-selected");

    await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
    await expect(page).toHaveURL(/\/view\/ai-workspace/);
    await expect(page.locator("umbfy-content-studio-view-host").first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "04-studio-ai-workspace");

    await page
      .locator("umbfy-content-studio-section-main-views a")
      .filter({ hasText: /Health/i })
      .first()
      .click();
    await page.waitForURL(/\/view\/health/, { timeout: 30_000 });
    await expect(
      page.locator("umbfy-content-studio-view-host").first(),
    ).toBeVisible({ timeout: 60_000 });
    await shot(page, "05-studio-health");

    await page.goBack();
    await page.waitForURL(/\/view\/ai-workspace/, { timeout: 30_000 });

    await page.goForward();
    await page.waitForURL(/\/view\/health/, { timeout: 30_000 });

    await page.reload();
    await page.waitForURL(/\/view\/health/, { timeout: 60_000 });
    await expect(page.locator("umbfy-content-studio-section").first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "06-studio-health-after-refresh");

    await page.goto(`${STUDIO_SECTION_PATH}/view/settings`);
    await expect(page.locator("umbfy-content-studio-view-host").first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "07-studio-settings");

    await page.goto(`${STUDIO_SECTION_PATH}/view/business-brand`);
    await expect(page.locator("umbfy-content-studio-view-host").first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "08-studio-business-brand");

    await openStudioSection(page, "overview");
    await expectOverviewReady(page);
    await toggleTheme(page, "dark");
    await shot(page, "09-studio-overview-dark");
    await toggleTheme(page, "light");
  });

  test("the start screen of Content has no Content Studio tabs", async ({ page }) => {
    test.setTimeout(120_000);
    await page.goto("/umbraco/section/content");
    await expect(page.getByRole("tab", { name: /Redirect URL Management/i }).first()).toBeVisible({ timeout: 60_000 });
    // The one that is left is the section in the top menu.
    await expect(page.getByRole("tab", { name: "Content Studio" })).toHaveCount(1);
    await expect(page.getByRole("tab", { name: "Business Intelligence" })).toHaveCount(0);
    await shot(page, "10-content-start-screen");
  });

  test("document workspace AI Studio + Health views remain available", async ({ page }) => {
    test.setTimeout(180_000);
    const documentKey = await discoverDocumentKey(page);
    expect(documentKey).toBeTruthy();

    await openAiStudio(page, documentKey);
    await shot(page, "11-document-ai-studio");

    await page.goto(
      `/umbraco/section/content/workspace/document/edit/${documentKey}/invariant/view/content-studio#check`,
    );
    await expect(page.locator("umbfy-content-studio-workspace").first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "12-document-health-seo");
  });
});
