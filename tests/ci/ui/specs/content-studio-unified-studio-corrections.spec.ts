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
} from "../helpers/content-studio-studio.js";
import path from "node:path";
import fs from "node:fs";

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m3101");

async function shot(page: import("@playwright/test").Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: true });
}

async function captureBearer(page: import("@playwright/test").Page): Promise<string> {
  let bearer = "";
  const onRequest = (req: import("@playwright/test").Request) => {
    const auth = req.headers()["authorization"];
    if (auth?.startsWith("Bearer ")) bearer = auth.slice(7);
  };
  page.on("request", onRequest);
  await page.goto("/umbraco/section/content");
  await page.waitForTimeout(2000);
  page.off("request", onRequest);
  return bearer;
}

test.describe("Content Studio M3.10.1 corrections", () => {
  test("multi-website selection, unassigned site, rapid changes, legacy bridge", async ({ page }) => {
    test.setTimeout(300_000);
    await login(page);
    await openStudioSection(page, "overview");
    await expectStudioNavVisible(page);
    await expectOverviewReady(page);

    const website = page.locator('[data-testid="cs-studio-website"]').first();
    await expect(website).toBeVisible({ timeout: 60_000 });
    const optionCount = await website.locator("option").count();
    expect(optionCount).toBeGreaterThan(0);

    const labels: string[] = [];
    for (let i = 0; i < optionCount; i++) {
      const text = ((await website.locator("option").nth(i).textContent()) ?? "").trim();
      const value = (await website.locator("option").nth(i).getAttribute("value")) ?? "";
      if (!value) continue;
      expect(text).not.toMatch(/^[0-9a-f-]{8,36}$/i);
      labels.push(text);
    }
    expect(labels.length).toBeGreaterThan(0);
    await shot(page, "20-multi-website-toolbar");

    // Prefer a site that looks unassigned / non-profile when possible.
    const unassignedHint = labels.find((l) => /global|config|unassigned/i.test(l));
    if (unassignedHint) {
      await selectStudioWebsite(page, unassignedHint);
      await page.waitForTimeout(1200);
      await expectOverviewReady(page);
      await shot(page, "21-unassigned-website-overview");
    }

    // Rapid website + culture thrash — UI must settle without stale hangs.
    for (const label of labels.slice(0, Math.min(labels.length, 3))) {
      await selectStudioWebsite(page, label);
      await selectStudioCulture(page, "en-US").catch(() => undefined);
      await selectStudioCulture(page, "en-GB").catch(() => undefined);
    }
    await expect(page.locator('[data-testid="cs-studio-toolbar"]').first()).toBeVisible();
    await expectOverviewReady(page);
    await shot(page, "22-rapid-site-culture-settle");

    // Admin with Studio section: legacy Content dashboard redirects into Studio.
    await page.goto("/umbraco/section/content/dashboard/content-studio");
    await page.waitForURL(/\/umbraco\/section\/content-studio\/view\//, { timeout: 60_000 });
    await expect(page.locator("umbfy-content-studio-section").first()).toBeVisible({ timeout: 60_000 });
    await shot(page, "23-admin-legacy-redirect");
  });

  test("document workspace remains available after Studio navigation", async ({ page }) => {
    test.setTimeout(180_000);
    await login(page);
    await openStudioSection(page, "overview");
    await expectOverviewReady(page);

    const documentKey =
      process.env.UMBFY_CI_DOCUMENT_KEY || "c035745c-ca60-4507-9c8a-8a7e7fcb6268";
    await openAiStudio(page, documentKey);
    await shot(page, "24-workspace-ai-studio-after-studio");
    await page.goto(
      `/umbraco/section/content/workspace/document/edit/${documentKey}/invariant/view/content-studio-health`,
    );
    await expect(page.locator("umbfy-content-studio-workspace").first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "25-workspace-health-after-studio");
  });
});

async function loginAs(
  page: import("@playwright/test").Page,
  email: string,
  password: string,
): Promise<boolean> {
  await page.goto("/umbraco/login");
  await page.locator('uui-input[name="username"] input, input[name="username"]').first().fill(email);
  await page.locator('uui-input[name="password"] input, input[name="password"]').first().fill(password);
  await page.locator('uui-button[type="submit"], button[type="submit"]').first().click();
  await page.waitForTimeout(5000);
  return !/login/.test(page.url());
}

async function setStudioSectionOnGroup(
  page: import("@playwright/test").Page,
  groupAlias: string,
  grant: boolean,
): Promise<boolean> {
  const bearer = await captureBearer(page);
  if (!bearer) return false;
  return page.evaluate(
    async ({ token, groupAlias, grant }) => {
      const list = await fetch("/umbraco/management/api/v1/user-group?skip=0&take=100", {
        headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
      });
      if (!list.ok) return false;
      const payload = (await list.json()) as { items?: Array<{ id?: string; alias?: string }> };
      const group = payload.items?.find((g) => g.alias === groupAlias);
      if (!group?.id) return false;
      const detail = await fetch(`/umbraco/management/api/v1/user-group/${group.id}`, {
        headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
      });
      if (!detail.ok) return false;
      const body = (await detail.json()) as {
        sections?: string[];
        [key: string]: unknown;
      };
      const sections = new Set((body.sections ?? []).filter(Boolean));
      if (grant) sections.add("Umbfy.ContentStudio.Section");
      else sections.delete("Umbfy.ContentStudio.Section");
      const put = await fetch(`/umbraco/management/api/v1/user-group/${group.id}`, {
        method: "PUT",
        headers: {
          Authorization: `Bearer ${token}`,
          Accept: "application/json",
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          ...body,
          sections: [...sections],
        }),
      });
      return put.ok;
    },
    { token: bearer, groupAlias, grant },
  );
}

async function grantStudioSectionToGroup(
  page: import("@playwright/test").Page,
  groupAlias: string,
): Promise<boolean> {
  return setStudioSectionOnGroup(page, groupAlias, true);
}

async function revokeStudioSectionFromGroup(
  page: import("@playwright/test").Page,
  groupAlias: string,
): Promise<boolean> {
  return setStudioSectionOnGroup(page, groupAlias, false);
}

test.describe("Content Studio M3.10.1 restricted editor permissions", () => {
  test("editor without Studio section keeps legacy dashboard (no Studio redirect)", async ({
    page,
    browser,
  }) => {
    test.setTimeout(180_000);
    const email = process.env.CS_M396_EDITOR_USER || "editor@local.test";
    const password = process.env.CS_M396_EDITOR_PASSWORD || "Editor_Val!dation_P@ss1";
    const groupAlias = process.env.CS_M396_EDITOR_GROUP || "m396RestrictedEditors";

    // Ensure prior grant runs do not leave Studio section on this group.
    await login(page);
    const revoked = await revokeStudioSectionFromGroup(page, groupAlias);
    if (!revoked) {
      test.skip(true, "could not revoke Studio section from restricted editor group");
    }

    const editorCtx = await browser.newContext({ ignoreHTTPSErrors: true });
    const editorPage = await editorCtx.newPage();
    if (!(await loginAs(editorPage, email, password))) {
      await editorCtx.close();
      test.skip(true, "restricted editor login unavailable");
    }

    await editorPage.goto(`${STUDIO_SECTION_PATH}/view/overview`);
    await editorPage.waitForTimeout(3000);
    expect(await editorPage.locator("umbfy-content-studio-section").count()).toBe(0);
    await shot(editorPage, "26-editor-unauthorized-studio-route");

    await editorPage.goto("/umbraco/section/content/dashboard/content-studio");
    await editorPage.waitForTimeout(4000);
    expect(/\/section\/content-studio\//.test(editorPage.url())).toBe(false);
    const compat =
      (await editorPage.locator('[data-testid="cs-legacy-compat"]').count()) > 0 ||
      (await editorPage.locator("umbfy-content-studio-dashboard").count()) > 0;
    expect(compat).toBe(true);
    await shot(editorPage, "27-editor-legacy-compat-dashboard");
    await editorCtx.close();
  });

  test("editor explicitly granted Studio section can open Studio", async ({ page, browser }) => {
    test.setTimeout(240_000);
    const adminEmail = process.env.UMBFY_CI_ADMIN_EMAIL || "admin@local.test";
    const adminPassword = process.env.UMBFY_CI_ADMIN_PASSWORD || "Env02_Val!dation_P@ss1";
    const editorEmail = process.env.CS_M396_EDITOR_USER || "editor@local.test";
    const editorPassword = process.env.CS_M396_EDITOR_PASSWORD || "Editor_Val!dation_P@ss1";
    const groupAlias = process.env.CS_M396_EDITOR_GROUP || "m396RestrictedEditors";

    await login(page);
    const granted = await grantStudioSectionToGroup(page, groupAlias);
    if (!granted) {
      test.skip(true, "could not grant Studio section to restricted editor group");
    }

    const editorCtx = await browser.newContext({ ignoreHTTPSErrors: true });
    const editorPage = await editorCtx.newPage();
    if (!(await loginAs(editorPage, editorEmail, editorPassword))) {
      await editorCtx.close();
      test.skip(true, "restricted editor login unavailable after grant");
    }

    await editorPage.goto(`${STUDIO_SECTION_PATH}/view/overview`);
    await expect(editorPage.locator("umbfy-content-studio-section").first()).toBeVisible({
      timeout: 60_000,
    });
    await expectOverviewReady(editorPage);
    await shot(editorPage, "28-editor-granted-studio-overview");

    // Website options must stay permission-scoped (human-readable, no foreign names required).
    const website = editorPage.locator('[data-testid="cs-studio-website"]').first();
    await expect(website).toBeVisible({ timeout: 60_000 });
    const count = await website.locator("option").count();
    for (let i = 0; i < count; i++) {
      const value = (await website.locator("option").nth(i).getAttribute("value")) ?? "";
      const label = ((await website.locator("option").nth(i).textContent()) ?? "").trim();
      if (!value) continue;
      expect(label).not.toMatch(/^[0-9a-f-]{8,36}$/i);
    }
    await editorCtx.close();
  });
});
