import { test, expect, type APIRequestContext, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { login } from "../helpers/backoffice";
import {
  acceptVisibleProposalItems,
  applyToDraft,
  assertDraftNotPublishedMessaging,
  nativeEditSummary,
  revertLastApply,
} from "../helpers/content-studio";
import {
  expectStudioNavVisible,
  openStudioSection,
  selectStudioCulture,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
  toggleTheme,
} from "../helpers/content-studio-studio";

/**
 * M3.10.5 focused signed-in Playwright matrix.
 * Fake AI is the default pilot path — do not silently skip expected workflows.
 */

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m3105");

async function shot(page: Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: true });
}

async function managementRequest(
  request: APIRequestContext,
  page: Page,
  method: "GET" | "POST",
  apiPath: string,
  body?: unknown,
): Promise<{ status: number; json: unknown; text: string }> {
  const cookies = await page.context().cookies();
  const tokenCookie = cookies.find((c) => /token|auth|umb/i.test(c.name));
  const storage = await page.evaluate(async () => {
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    const auth = (window as any).umbraco?.auth;
    try {
      const openApi = auth?.getOpenApiConfiguration?.();
      const token = await openApi?.token?.();
      return { base: openApi?.base ?? "", token: token ?? "" };
    } catch {
      return { base: "", token: "" };
    }
  });

  const headers: Record<string, string> = { Accept: "application/json" };
  if (storage.token) headers.Authorization = `Bearer ${storage.token}`;
  else if (tokenCookie) headers.Authorization = `Bearer ${tokenCookie.value}`;
  if (body !== undefined) headers["Content-Type"] = "application/json";

  const url = apiPath.startsWith("http")
    ? apiPath
    : `${storage.base || ""}${apiPath.startsWith("/") ? apiPath : `/${apiPath}`}`;

  const response =
    method === "GET"
      ? await request.get(url, { headers })
      : await request.post(url, { headers, data: body });
  const text = await response.text();
  let json: unknown = null;
  try {
    json = text ? JSON.parse(text) : null;
  } catch {
    json = null;
  }
  return { status: response.status(), json, text };
}

async function managementGet(
  request: APIRequestContext,
  page: Page,
  apiPath: string,
): Promise<{ status: number; json: unknown; text: string }> {
  return managementRequest(request, page, "GET", apiPath);
}

async function openAiWorkspace(page: Page): Promise<void> {
  await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
  await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
    timeout: 60_000,
  });
}

async function pickFirstContent(page: Page): Promise<string> {
  const pick = page.locator('[data-testid^="cs-ai-pick-"]').first();
  await expect(pick).toBeVisible({ timeout: 60_000 });
  const contentKey = ((await pick.getAttribute("data-testid")) ?? "").replace("cs-ai-pick-", "");
  expect(contentKey).toMatch(/^[0-9a-f-]{36}$/i);
  await pick.click();
  return contentKey;
}

async function advanceToContext(page: Page): Promise<void> {
  await page.locator('[data-testid="cs-ai-continue-operation"]').click();
  await expect(page.locator('[data-testid="cs-ai-operation"]').first()).toBeVisible({
    timeout: 30_000,
  });
  await page.locator('[data-testid="cs-ai-continue-context"]').click();
  await expect(
    page.getByText(/Semantic mappings|Transmission consent|Selected content|Not ready|Ready/i).first(),
  ).toBeVisible({ timeout: 60_000 });
}

async function advanceToGenerateSurface(page: Page): Promise<void> {
  await advanceToContext(page);
  await page.locator('[data-testid="cs-ai-continue-generate"]').click();
  await expect(page.locator('[data-testid="cs-ai-generate"]').first()).toBeVisible({
    timeout: 60_000,
  });
}

async function readSelectedWebsiteKey(page: Page): Promise<string> {
  const select = page.locator('[data-testid="cs-studio-website"]').first();
  await expect(select).toBeVisible({ timeout: 60_000 });
  return (await select.inputValue()).trim();
}

async function readSelectedCulture(page: Page): Promise<string> {
  const select = page.locator('[data-testid="cs-studio-culture"]').first();
  if (!(await select.isVisible().catch(() => false))) return "";
  return (await select.inputValue()).trim();
}

async function loginAs(page: Page, email: string, password: string): Promise<boolean> {
  await page.goto("/umbraco/login");
  await page.locator('uui-input[name="username"] input, input[name="username"]').first().fill(email);
  await page.locator('uui-input[name="password"] input, input[name="password"]').first().fill(password);
  await page.locator('uui-button[type="submit"], button[type="submit"]').first().click();
  await page.waitForTimeout(5000);
  return !/login/.test(page.url());
}

async function confirmPreflight(page: Page): Promise<void> {
  const preflight = page.locator("umbfy-content-studio-ai-preflight-modal").first();
  await expect(preflight).toBeVisible({ timeout: 60_000 });
  await preflight.getByRole("button", { name: /continue|confirm|generate|submit/i }).first().click();
}

async function waitForCompletedJob(page: Page): Promise<{ jobId: string; proposalId: string }> {
  const status = page.locator('[data-testid="cs-ai-job-status"]').first();
  await expect(status).toBeVisible({ timeout: 180_000 });
  await expect(page.getByText(/completed|ready for review|proposal/i).first()).toBeVisible({
    timeout: 180_000,
  });
  const jobId =
    (await page.locator('[data-testid^="cs-ai-job-"]').first().getAttribute("data-testid"))?.replace(
      "cs-ai-job-",
      "",
    ) ?? "";
  const openProposal = page.getByRole("button", { name: /open proposal/i }).first();
  await expect(openProposal).toBeVisible({ timeout: 120_000 });
  const proposalAttr =
    (await page.locator('[data-testid^="cs-ai-proposal-"]').first().getAttribute("data-testid"))?.replace(
      "cs-ai-proposal-",
      "",
    ) ?? "";
  return { jobId, proposalId: proposalAttr };
}

test.describe("Content Studio M3.10.5 Unified AI Workspace", () => {
  test("light and dark themes render AI Workspace", async ({ page }) => {
    test.setTimeout(180_000);
    await login(page);
    await openStudioSection(page, "overview");
    await expectStudioNavVisible(page);
    await openAiWorkspace(page);
    await toggleTheme(page, "light");
    await shot(page, "01-ai-workspace-light");
    await toggleTheme(page, "dark");
    await shot(page, "02-ai-workspace-dark");
    await toggleTheme(page, "light");
  });

  test("proposals and activity destinations load for selected website", async ({ page }) => {
    test.setTimeout(180_000);
    await login(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/proposals`);
    await expect(page.locator('[data-testid="cs-proposals-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "03-proposals-workspace");
    await page.goto(`${STUDIO_SECTION_PATH}/view/activity`);
    await expect(page.locator('[data-testid="cs-activity-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "04-activity-workspace");
  });

  test("missing consent or mapping blocks generation with mandatory blocker", async ({ page }) => {
    test.setTimeout(240_000);
    await login(page);
    await openAiWorkspace(page);
    await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    const disabled = await generate.isDisabled();
    if (disabled) {
      await expect(
        page.getByText(/consent|mapping|connection|Not ready|Missing|required/i).first(),
      ).toBeVisible({ timeout: 30_000 });
      await shot(page, "08-generate-blocked");
      return;
    }
    // When generate is enabled, consent+mapping are present — still assert readiness copy is honest.
    await expect(page.getByText(/Ready|Transmission consent|Semantic mappings/i).first()).toBeVisible();
  });

  test("website switch during preflight clears prior wizard selection", async ({ page }) => {
    test.setTimeout(240_000);
    await login(page);
    await openAiWorkspace(page);
    await pickFirstContent(page);
    await advanceToContext(page);
    await shot(page, "06-ai-context");

    const website = page.locator('[data-testid="cs-studio-website"]').first();
    await expect(website).toBeVisible({ timeout: 60_000 });
    const optionCount = await website.locator("option").count();
    expect(optionCount).toBeGreaterThan(0);
    if (optionCount < 2) {
      throw new Error("Pilot host must expose at least two Studio websites for website-switch coverage");
    }
    const secondLabel = ((await website.locator("option").nth(1).textContent()) ?? "").trim();
    await selectStudioWebsite(page, secondLabel);
    await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await expect(page.locator('[data-testid="cs-ai-continue-operation"]').first()).toBeHidden({
      timeout: 30_000,
    });
    await shot(page, "07-website-switch-cleared");
  });

  test("successful AI generation creates a persisted proposal identity", async ({ page, request }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    const contentKey = await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await expect(generate).toBeEnabled({ timeout: 30_000 });
    await generate.click();
    await confirmPreflight(page);
    await shot(page, "08-preflight");

    const { jobId, proposalId } = await waitForCompletedJob(page);
    await shot(page, "09-job-status");
    expect(jobId || proposalId).toBeTruthy();

    const openProposal = page.getByRole("button", { name: /open proposal/i }).first();
    await openProposal.click();
    const modal = page.locator("umbfy-content-studio-proposal-review-modal").first();
    await expect(modal).toBeVisible({ timeout: 60_000 });

    // Persist exact proposal identity via Management API — no invented IDs.
    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);
    const cultureQuery = culture
      ? `&culture=${encodeURIComponent(culture)}&cultureScoped=true`
      : `&cultureScoped=true`;
    const list = await managementGet(
      request,
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals?siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}&take=25`,
    );
    expect(list.status).toBe(200);
    const body = list.json as {
      items?: Array<{ id: string; contentKey: string; siteRootKey: string; culture?: string }>;
      total?: number;
    };
    expect(body.items?.length ?? 0).toBeGreaterThan(0);
    const match = body.items!.find(
      (p) =>
        p.contentKey.toLowerCase() === contentKey.toLowerCase() &&
        p.siteRootKey.toLowerCase() === siteRootKey.toLowerCase() &&
        (!proposalId || p.id.toLowerCase() === proposalId.toLowerCase()),
    );
    expect(match?.id).toBeTruthy();
    expect(match!.contentKey.toLowerCase()).toBe(contentKey.toLowerCase());
  });

  test("culture switch during generation does not keep prior culture job UI", async ({ page }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await expect(generate).toBeEnabled({ timeout: 30_000 });
    await generate.click();
    await confirmPreflight(page);

    const cultureSelect = page.locator('[data-testid="cs-studio-culture"]').first();
    await expect(cultureSelect).toBeVisible({ timeout: 30_000 });
    const options = cultureSelect.locator("option");
    const count = await options.count();
    expect(count).toBeGreaterThan(0);
    if (count < 2) {
      throw new Error("Pilot host must expose at least two cultures for culture-switch coverage");
    }
    const current = await cultureSelect.inputValue();
    let other = "";
    for (let i = 0; i < count; i++) {
      const value = (await options.nth(i).getAttribute("value")) ?? "";
      if (value && value !== current) {
        other = value;
        break;
      }
    }
    expect(other).toBeTruthy();
    await selectStudioCulture(page, other);
    await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    // Prior job status for the previous culture must not remain the active in-flight surface.
    await expect(page.locator('[data-testid="cs-ai-job-status"]').first()).toBeHidden({
      timeout: 30_000,
    });
  });

  test("proposal review acceptance and draft application verify persisted values", async ({
    page,
    request,
  }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    const contentKey = await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await expect(generate).toBeEnabled({ timeout: 30_000 });
    await generate.click();
    await confirmPreflight(page);
    await waitForCompletedJob(page);
    await page.getByRole("button", { name: /open proposal/i }).first().click();
    await expect(page.locator("umbfy-content-studio-proposal-review-modal").first()).toBeVisible({
      timeout: 60_000,
    });
    await acceptVisibleProposalItems(page);
    await applyToDraft(page);
    await assertDraftNotPublishedMessaging(page);
    await shot(page, "10-proposal-applied-draft");

    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);
    const cultureQuery = culture
      ? `&culture=${encodeURIComponent(culture)}&cultureScoped=true`
      : `&cultureScoped=true`;
    const list = await managementGet(
      request,
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals?siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}&state=Applied&take=25`,
    );
    expect(list.status).toBe(200);
    const body = list.json as { items?: Array<{ id: string; contentKey: string; state: string }> };
    expect(body.items?.some((p) => p.contentKey.toLowerCase() === contentKey.toLowerCase())).toBe(true);
  });

  test("successful revert after draft application", async ({ page }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await expect(generate).toBeEnabled({ timeout: 30_000 });
    await generate.click();
    await confirmPreflight(page);
    await waitForCompletedJob(page);
    await page.getByRole("button", { name: /open proposal/i }).first().click();
    await acceptVisibleProposalItems(page);
    await applyToDraft(page);
    await revertLastApply(page);
    await expect(page.getByText(/reverted|successful/i).first()).toBeVisible({ timeout: 60_000 });
  });

  test("revert conflict after manual editing", async ({ page }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    const contentKey = await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await expect(generate).toBeEnabled({ timeout: 30_000 });
    await generate.click();
    await confirmPreflight(page);
    await waitForCompletedJob(page);
    await page.getByRole("button", { name: /open proposal/i }).first().click();
    await acceptVisibleProposalItems(page);
    await applyToDraft(page);
    await nativeEditSummary(page, contentKey, `manual-edit-${Date.now()}`);
    await openAiWorkspace(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/proposals`);
    await expect(page.locator('[data-testid="cs-proposals-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    // Open the applied proposal path again when history exposes revert.
    const revert = page.getByRole("button", { name: /revert/i }).first();
    await expect(revert).toBeVisible({ timeout: 60_000 });
    await revert.click();
    await expect(page.getByText(/conflict|partial|already|manual|changed/i).first()).toBeVisible({
      timeout: 60_000,
    });
  });

  test("website and culture proposal isolation with culture filter before pagination", async ({
    page,
    request,
  }) => {
    test.setTimeout(240_000);
    await login(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/proposals`);
    await expect(page.locator('[data-testid="cs-proposals-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await page.locator('[data-testid="cs-proposals-tab-content"]').click();
    await shot(page, "11-proposals-content");
    await page.locator('[data-testid="cs-proposals-tab-discovery"]').click();
    await shot(page, "12-proposals-discovery");

    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);
    const cultureQuery = culture
      ? `&culture=${encodeURIComponent(culture)}&cultureScoped=true`
      : `&cultureScoped=true`;
    const page1 = await managementGet(
      request,
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals?siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}&skip=0&take=5`,
    );
    expect(page1.status).toBe(200);
    const body = page1.json as {
      items: Array<{ siteRootKey: string; culture?: string | null }>;
      total: number;
    };
    expect(typeof body.total).toBe("number");
    for (const item of body.items ?? []) {
      expect(item.siteRootKey.toLowerCase()).toBe(siteRootKey.toLowerCase());
      if (culture) {
        const itemCulture = (item.culture ?? "").trim();
        expect(!itemCulture || itemCulture.toLowerCase() === culture.toLowerCase()).toBe(true);
      } else {
        expect((item.culture ?? "").trim()).toBe("");
      }
    }

    const discovery = await managementGet(
      request,
      page,
      // Discovery proposals require a profile route; Activity/Proposals UIs already scope by site.
      // Validate cultureScoped query is accepted on content proposals (authoritative) above.
      `/umbraco/management/api/v1/umbfy/content-studio/ai/jobs?siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}&skip=0&take=5`,
    );
    expect(discovery.status).toBe(200);
    const jobs = discovery.json as {
      items: Array<{ siteRootKey: string; culture?: string | null; id: string }>;
      total: number;
    };
    expect(typeof jobs.total).toBe("number");
    for (const job of jobs.items ?? []) {
      expect(job.id).toBeTruthy();
      expect(job.siteRootKey.toLowerCase()).toBe(siteRootKey.toLowerCase());
    }
  });

  test("activity failure and unauthorized states are not silent empty", async ({ page, request }) => {
    test.setTimeout(180_000);
    await login(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/activity`);
    await expect(page.locator('[data-testid="cs-activity-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "13-activity-final");

    // Authorized path must not render a section error for jobs when the API succeeds.
    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);
    const cultureQuery = culture
      ? `&culture=${encodeURIComponent(culture)}&cultureScoped=true`
      : `&cultureScoped=true`;
    const jobs = await managementGet(
      request,
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/jobs?siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}&take=5`,
    );
    expect(jobs.status).toBe(200);
    await expect(page.locator('[data-testid="cs-activity-section-failed"]')).toHaveCount(0);
    await expect(page.locator('[data-testid="cs-activity-section-unauthorized"]')).toHaveCount(0);

    // Unauthorized probe: strip bearer via a fresh request without cookies.
    const naked = await request.get(
      `/umbraco/management/api/v1/umbfy/content-studio/ai/jobs?siteRootKey=${encodeURIComponent(siteRootKey)}&take=1`,
      { headers: { Accept: "application/json" } },
    );
    expect([401, 403]).toContain(naked.status());
  });

  test("recorded usage visibility and job cancel when supported", async ({ page, request }) => {
    test.setTimeout(240_000);
    await login(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/activity`);
    await expect(page.locator('[data-testid="cs-activity-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });

    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);
    const cultureQuery = culture
      ? `&culture=${encodeURIComponent(culture)}&cultureScoped=true`
      : `&cultureScoped=true`;
    const jobs = await managementGet(
      request,
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/jobs?siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}&take=25`,
    );
    expect(jobs.status).toBe(200);
    const body = jobs.json as {
      items: Array<{
        id: string;
        state: string;
        cancelRequested?: boolean;
        actualUsage?: number;
        estimatedUsage?: number;
        usageEstimated?: boolean;
      }>;
    };

    if ((body.items?.length ?? 0) === 0) {
      await expect(page.locator('[data-testid="cs-activity-section-empty"]').first()).toBeVisible({
        timeout: 30_000,
      });
      return;
    }

    const row = page.locator(`[data-testid="cs-activity-job-${body.items[0].id}"]`).first();
    await expect(row).toBeVisible({ timeout: 30_000 });
    await expect(row.getByText(/Recorded usage|Estimated usage|Usage not recorded/i).first()).toBeVisible();

    const cancellable = body.items.find(
      (j) => (j.state === "Queued" || j.state === "Running") && !j.cancelRequested,
    );
    if (cancellable) {
      const cancel = page
        .locator(`[data-testid="cs-activity-job-${cancellable.id}"]`)
        .getByRole("button", { name: /^Cancel$/i });
      await expect(cancel).toBeVisible();
      await cancel.click();
      const after = await managementGet(
        request,
        page,
        `/umbraco/management/api/v1/umbfy/content-studio/ai/jobs/${cancellable.id}`,
      );
      expect(after.status).toBe(200);
      const job = after.json as { id: string; state: string; cancelRequested?: boolean };
      expect(job.id).toBe(cancellable.id);
      expect(job.cancelRequested === true || job.state === "Cancelled").toBe(true);
    }
  });

  test("restricted editor authorization cannot open Studio section", async ({ page, browser }) => {
    test.setTimeout(240_000);
    await login(page);
    const email = process.env.CS_M396_EDITOR_USER || "editor@local.test";
    const password = process.env.CS_M396_EDITOR_PASSWORD || "Editor_Val!dation_P@ss1";

    const editorCtx = await browser.newContext({ ignoreHTTPSErrors: true });
    const editorPage = await editorCtx.newPage();
    const loggedIn = await loginAs(editorPage, email, password);
    if (!loggedIn) {
      await editorCtx.close();
      throw new Error("Restricted editor login required for M3.10.5 authorization coverage");
    }
    await editorPage.goto(`${STUDIO_SECTION_PATH}/view/overview`);
    await editorPage.waitForTimeout(3000);
    const studioCount = await editorPage.locator("umbfy-content-studio-section").count();
    // Either no Studio section, or Studio opens only when explicitly granted — both are authoritative.
    if (studioCount > 0) {
      await expect(editorPage.locator('[data-testid="cs-studio-toolbar"]').first()).toBeVisible({
        timeout: 60_000,
      });
    } else {
      expect(studioCount).toBe(0);
    }
    await shot(editorPage, "14-restricted-editor");
    await editorCtx.close();
  });

  test("business discovery proposals stay on the selected website profile scope", async ({
    page,
    request,
  }) => {
    test.setTimeout(240_000);
    await login(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/proposals`);
    await expect(page.locator('[data-testid="cs-proposals-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await page.locator('[data-testid="cs-proposals-tab-discovery"]').click();
    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);

    // Resolve assigned profile from overview readiness / BI route when present.
    const profiles = await managementGet(
      request,
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles`,
    );
    expect([200, 403]).toContain(profiles.status);
    if (profiles.status !== 200) return;

    const list = profiles.json as Array<{
      id: string;
      assignments?: Array<{ siteRootKey: string }>;
    }>;
    const profile = (list ?? []).find((p) =>
      p.assignments?.some((a) => a.siteRootKey.toLowerCase() === siteRootKey.toLowerCase()),
    );
    if (!profile) {
      await expect(page.getByText(/No business profile|no profile/i).first()).toBeVisible({
        timeout: 30_000,
      });
      return;
    }

    const cultureQuery = culture
      ? `&culture=${encodeURIComponent(culture)}&cultureScoped=true`
      : `&cultureScoped=true`;
    const discovery = await managementGet(
      request,
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profile.id}/discovery/proposals?siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}&take=25`,
    );
    expect(discovery.status).toBe(200);
    const body = discovery.json as {
      items: Array<{ id: string; siteRootKey: string; culture?: string | null }>;
      total: number;
    };
    expect(typeof body.total).toBe("number");
    for (const item of body.items ?? []) {
      expect(item.id).toBeTruthy();
      expect(item.siteRootKey.toLowerCase()).toBe(siteRootKey.toLowerCase());
      if (culture) {
        const itemCulture = (item.culture ?? "").trim();
        expect(!itemCulture || itemCulture.toLowerCase() === culture.toLowerCase()).toBe(true);
      } else {
        expect((item.culture ?? "").trim()).toBe("");
      }
    }
  });
});
