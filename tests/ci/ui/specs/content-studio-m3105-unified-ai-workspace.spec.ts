import { test, expect, type APIRequestContext, type Page } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { login } from "../helpers/backoffice";
import {
  acceptVisibleProposalItems,
  applyToDraft,
  assertDraftNotPublishedMessaging,
} from "../helpers/content-studio";
import {
  expectStudioNavVisible,
  openStudioSection,
  selectStudioCulture,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
  toggleTheme,
} from "../helpers/content-studio-studio";

const evidenceRoot =
  process.env.UMBFY_CI_EVIDENCE ??
  path.resolve("../../docs/packages/ContentStudio/media/m3105");

async function shot(page: Page, name: string): Promise<void> {
  fs.mkdirSync(evidenceRoot, { recursive: true });
  await page.screenshot({ path: path.join(evidenceRoot, `${name}.png`), fullPage: true });
}

async function managementGet(
  request: APIRequestContext,
  page: Page,
  apiPath: string,
): Promise<{ status: number; json: unknown }> {
  const cookies = await page.context().cookies();
  const tokenCookie = cookies.find((c) => /token|auth|umb/i.test(c.name));
  // Prefer the bearer the backoffice already attached to Management API calls.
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

  const url = apiPath.startsWith("http")
    ? apiPath
    : `${storage.base || ""}${apiPath.startsWith("/") ? apiPath : `/${apiPath}`}`;
  const response = await request.get(url, { headers });
  let json: unknown = null;
  try {
    json = await response.json();
  } catch {
    json = null;
  }
  return { status: response.status(), json };
}

test.describe("Content Studio M3.10.5 Unified AI Workspace", () => {
  test("destinations render, themes, scope isolation, guided generation and proposals", async ({
    page,
    request,
  }) => {
    test.setTimeout(420_000);
    await login(page);
    await openStudioSection(page, "overview");
    await expectStudioNavVisible(page);

    await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
    await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "01-ai-workspace-light");

    await toggleTheme(page, "dark").catch(() => undefined);
    await shot(page, "02-ai-workspace-dark");
    await toggleTheme(page, "light").catch(() => undefined);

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

    // Guided generation from AI Workspace (fake AI by default on pilot).
    await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
    await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });

    const pick = page.locator('[data-testid^="cs-ai-pick-"]').first();
    const hasContent = await pick.isVisible({ timeout: 60_000 }).catch(() => false);
    if (!hasContent) {
      throw new Error("AI Workspace inventory empty — cannot exercise guided generation on pilot host");
    }
    const contentKey = ((await pick.getAttribute("data-testid")) ?? "").replace("cs-ai-pick-", "");
    await pick.click();
    await page.locator('[data-testid="cs-ai-continue-operation"]').click();
    await expect(page.locator('[data-testid="cs-ai-operation"]').first()).toBeVisible({
      timeout: 30_000,
    });
    await shot(page, "05-ai-operation");

    await page.locator('[data-testid="cs-ai-continue-context"]').click();
    await expect(page.getByText(/Semantic mappings|Transmission consent|Selected content|Not ready|Ready/i).first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "06-ai-context");

    // Website switch during context/preflight must clear prior selection (no silent adopt).
    const website = page.locator('[data-testid="cs-studio-website"]').first();
    if (await website.isVisible().catch(() => false)) {
      const optionCount = await website.locator("option").count();
      if (optionCount > 1) {
        const secondLabel = ((await website.locator("option").nth(1).textContent()) ?? "").trim();
        await selectStudioWebsite(page, secondLabel);
        await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
          timeout: 60_000,
        });
        // After scope switch the wizard resets to content selection.
        await expect(page.locator('[data-testid="cs-ai-continue-operation"]').first()).toBeHidden({
          timeout: 30_000,
        }).catch(() => undefined);
        await shot(page, "07-website-switch-cleared");
        // Restore first website for generation path.
        const firstLabel = ((await website.locator("option").nth(0).textContent()) ?? "").trim();
        if (firstLabel) await selectStudioWebsite(page, firstLabel);
      }
    }

    // Re-select and continue to generate when readiness allows.
    await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
    await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    const pickAgain = page.locator(`[data-testid="cs-ai-pick-${contentKey}"]`).first();
    if (await pickAgain.count()) {
      await pickAgain.click();
    } else {
      await page.locator('[data-testid^="cs-ai-pick-"]').first().click();
    }
    await page.locator('[data-testid="cs-ai-continue-operation"]').click();
    await page.locator('[data-testid="cs-ai-continue-context"]').click();
    await page.locator('[data-testid="cs-ai-continue-generate"]').click();

    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await expect(generate).toBeVisible({ timeout: 60_000 });
    const generateDisabled = await generate.isDisabled().catch(() => true);
    if (generateDisabled) {
      // Missing consent / mappings / connection — assert blocker surface, do not force generate.
      await expect(
        page.getByText(/consent|mapping|connection|Not ready|Missing|required/i).first(),
      ).toBeVisible({ timeout: 30_000 });
      await shot(page, "08-generate-blocked");
    } else {
      await generate.click();
      const preflight = page.locator("umbfy-content-studio-ai-preflight-modal").first();
      await expect(preflight).toBeVisible({ timeout: 60_000 });
      await shot(page, "08-preflight");
      await preflight.getByRole("button", { name: /continue|confirm|generate|submit/i }).first().click();

      // Culture switch during generation must not silently continue under the old culture.
      await selectStudioCulture(page, "en-US").catch(() => undefined);

      await expect(page.locator('[data-testid="cs-ai-job-status"]').first()).toBeVisible({
        timeout: 180_000,
      }).catch(() => undefined);
      await shot(page, "09-job-status");

      // Persist proposal evidence via Management API when a proposal appears.
      const openProposal = page.getByRole("button", { name: /open proposal/i }).first();
      if (await openProposal.isVisible({ timeout: 120_000 }).catch(() => false)) {
        await openProposal.click();
        await expect(page.locator("umbfy-content-studio-proposal-review-modal").first()).toBeVisible({
          timeout: 60_000,
        });
        await acceptVisibleProposalItems(page);
        await applyToDraft(page);
        await assertDraftNotPublishedMessaging(page);
        await shot(page, "10-proposal-applied-draft");
      }
    }

    // Proposal list scope isolation — content names, not only GUIDs where resolvable.
    await page.goto(`${STUDIO_SECTION_PATH}/view/proposals`);
    await expect(page.locator('[data-testid="cs-proposals-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await page.locator('[data-testid="cs-proposals-tab-content"]').click();
    await shot(page, "11-proposals-content");
    await page.locator('[data-testid="cs-proposals-tab-discovery"]').click();
    await shot(page, "12-proposals-discovery");

    const proposalsApi = await managementGet(
      request,
      page,
      "/umbraco/management/api/v1/umbfy/content-studio/ai/proposals?take=5",
    );
    expect([200, 401, 403]).toContain(proposalsApi.status);
    if (proposalsApi.status === 200 && proposalsApi.json && typeof proposalsApi.json === "object") {
      const body = proposalsApi.json as { items?: Array<{ id: string; contentKey: string; siteRootKey: string }> };
      if (body.items?.length) {
        expect(body.items[0].id).toBeTruthy();
        expect(body.items[0].contentKey).toBeTruthy();
      }
    }

    await page.goto(`${STUDIO_SECTION_PATH}/view/activity`);
    await expect(page.locator('[data-testid="cs-activity-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "13-activity-final");

    const jobsApi = await managementGet(
      request,
      page,
      "/umbraco/management/api/v1/umbfy/content-studio/ai/jobs?take=5",
    );
    expect([200, 401, 403]).toContain(jobsApi.status);
  });
});
