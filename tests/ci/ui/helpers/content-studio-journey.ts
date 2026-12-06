import { expect, type Page } from "@playwright/test";
import {
  selectStudioCulture,
  selectStudioWebsite,
  STUDIO_SECTION_PATH,
} from "./content-studio-studio";
import {
  acceptVisibleProposalItems,
  applyToDraft,
  assertDraftNotPublishedMessaging,
  revertLastApply,
} from "./content-studio";

const bearerByPage = new WeakMap<Page, string>();

export async function assertLoadedPackageVersion(
  page: Page,
  expectedVersion: string,
): Promise<void> {
  const response = await page.request.get("/App_Plugins/UMBFY.ContentStudio/umbraco-package.json");
  expect(response.ok(), `umbraco-package.json HTTP ${response.status()}`).toBeTruthy();
  const body = (await response.json()) as { version?: string; id?: string };
  expect(body.id).toBe("UMBFY.Umbraco.ContentStudio");
  expect(
    body.version,
    `Host must load Content Studio ${expectedVersion} before Playwright (got ${body.version})`,
  ).toBe(expectedVersion);
}

export async function captureBearer(page: Page): Promise<string> {
  const cached = bearerByPage.get(page);
  if (cached) return cached;

  let bearer = "";
  const onRequest = (req: { headers: () => Record<string, string> }) => {
    const auth = req.headers()["authorization"];
    if (auth?.startsWith("Bearer ")) bearer = auth.slice(7);
  };
  page.on("request", onRequest);
  const current = page.url();
  if (/\/umbraco\//i.test(current) && !/\/login/i.test(current)) {
    await page.reload({ waitUntil: "domcontentloaded" });
  } else {
    await page.goto(`${STUDIO_SECTION_PATH}/view/overview`);
  }
  await page.waitForTimeout(2500);
  page.off("request", onRequest);
  expect(bearer, "Management API bearer required for persisted-state assertions").toBeTruthy();
  bearerByPage.set(page, bearer);
  return bearer;
}

export async function managementGet(
  page: Page,
  apiPath: string,
): Promise<{ status: number; json: unknown; text: string }> {
  return managementRequest(page, "GET", apiPath);
}

export async function managementPost(
  page: Page,
  apiPath: string,
  body?: unknown,
): Promise<{ status: number; json: unknown; text: string }> {
  return managementRequest(page, "POST", apiPath, body);
}

async function managementRequest(
  page: Page,
  method: "GET" | "POST",
  apiPath: string,
  body?: unknown,
): Promise<{ status: number; json: unknown; text: string }> {
  const token = await captureBearer(page);
  const headers: Record<string, string> = {
    Accept: "application/json",
    Authorization: `Bearer ${token}`,
  };
  if (body !== undefined) headers["Content-Type"] = "application/json";
  const url = apiPath.startsWith("/") ? apiPath : `/${apiPath}`;
  const response =
    method === "GET"
      ? await page.request.get(url, { headers })
      : await page.request.post(url, { headers, data: body });
  const text = await response.text();
  let json: unknown = null;
  try {
    json = text ? JSON.parse(text) : null;
  } catch {
    json = null;
  }
  return { status: response.status(), json, text };
}

export async function openAiWorkspace(page: Page): Promise<void> {
  await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
  await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
    timeout: 60_000,
  });
}

export async function pickFirstContent(page: Page): Promise<string> {
  const preferredKey = process.env.UMBFY_CI_DOCUMENT_KEY?.trim();
  if (preferredKey) {
    const preferred = page.locator(`[data-testid="cs-ai-pick-${preferredKey}"]`).first();
    if (await preferred.isVisible().catch(() => false)) {
      await preferred.click();
      return preferredKey;
    }
  }
  const pick = page.locator('[data-testid^="cs-ai-pick-"]').first();
  await expect(pick).toBeVisible({ timeout: 60_000 });
  const contentKey = ((await pick.getAttribute("data-testid")) ?? "").replace("cs-ai-pick-", "");
  expect(contentKey).toMatch(/^[0-9a-f-]{36}$/i);
  await pick.click();
  return contentKey;
}

const DEFAULT_CONSENT_CATEGORIES = [
  "mapped-text-fields",
  "brief-text",
  "semantic-guidance",
  "media-alt-text-and-filenames",
  "business-knowledge-text",
];

/** Ensure active transmission consent exists for enabled Pilot Fake connections on the site. */
export async function ensureTransmissionConsent(page: Page, siteRootKey: string): Promise<void> {
  await captureBearer(page);
  const connections = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/ai/connections`,
  );
  expect(connections.status).toBe(200);
  const enabledFake = (
    (connections.json as Array<{
      id: string;
      providerId?: string;
      enabled?: boolean;
      displayName?: string;
    }>) ?? []
  ).filter(
    (c) =>
      c.enabled !== false &&
      (c.providerId === "umbfy.contentstudio.ai.pilot-fake" || /pilot-fake/i.test(c.providerId ?? "")),
  );
  expect(enabledFake.length, "Enabled Pilot Fake AI connection required").toBeGreaterThan(0);

  // Prefer the canonical Pilot Fake AI connection, then any remaining enabled fakes the UI may pick.
  const preferred = [
    ...enabledFake.filter((c) => /^Pilot Fake AI$/i.test(c.displayName ?? "")),
    ...enabledFake,
  ].filter((c, i, arr) => arr.findIndex((x) => x.id === c.id) === i);

  const consentList = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/ai/consent?siteRootKey=${encodeURIComponent(siteRootKey)}`,
  );
  expect(consentList.status).toBe(200);
  const activeByConnection = new Set(
    (
      (consentList.json as Array<{ connectionId: string; revoked?: boolean; active?: boolean }>) ?? []
    )
      .filter((c) => c.revoked !== true && c.active !== false)
      .map((c) => c.connectionId),
  );

  // Heal every enabled Fake connection that lacks active consent so whichever the UI
  // auto-selects first remains generation-ready after negative consent tests.
  for (const connection of preferred) {
    if (activeByConnection.has(connection.id)) continue;
    const grant = await managementPost(page, `/umbraco/management/api/v1/umbfy/content-studio/ai/consent`, {
      connectionId: connection.id,
      siteRootKey,
      dataCategories: DEFAULT_CONSENT_CATEGORIES,
      policyVersion: "content-studio-transmission-consent-v1",
      acknowledged: true,
    });
    expect([200, 201, 409]).toContain(grant.status);
  }
}

/** Content selection cleared after website/culture switch (Continue stays in DOM, disabled). */
export async function expectAiSelectionCleared(page: Page): Promise<void> {
  const continueBtn = page.locator('[data-testid="cs-ai-continue-operation"]').first();
  await expect(continueBtn).toBeVisible({ timeout: 30_000 });
  await expect
    .poll(
      async () => {
        const disabled = await continueBtn.getAttribute("disabled");
        const aria = await continueBtn.getAttribute("aria-disabled");
        return disabled !== null || aria === "true";
      },
      { timeout: 30_000 },
    )
    .toBe(true);
  await expect(page.locator(".selected-summary").first()).toBeHidden({ timeout: 10_000 }).catch(
    () => undefined,
  );
  const selected = page.locator('[data-testid^="cs-ai-pick-"][aria-selected="true"]');
  await expect(selected).toHaveCount(0);
}

export async function advanceToGenerateSurface(page: Page): Promise<void> {
  await page.locator('[data-testid="cs-ai-continue-operation"]').click();
  await expect(page.locator('[data-testid="cs-ai-operation"]').first()).toBeVisible({
    timeout: 30_000,
  });
  await page.locator('[data-testid="cs-ai-continue-context"]').click();
  await expect(
    page.getByText(/Semantic mappings|Transmission consent|Selected content|Not ready|Ready/i).first(),
  ).toBeVisible({ timeout: 60_000 });
  await page.locator('[data-testid="cs-ai-continue-generate"]').click();
  await expect(page.locator('[data-testid="cs-ai-generate"]').first()).toBeVisible({
    timeout: 60_000,
  });
}

export async function expectGenerateEnabled(page: Page): Promise<void> {
  const generate = page.locator('[data-testid="cs-ai-generate"]').first();
  await expect(generate).toBeVisible({ timeout: 60_000 });
  await expect
    .poll(
      async () => {
        const disabled = await generate.getAttribute("disabled");
        const aria = await generate.getAttribute("aria-disabled");
        return disabled === null && aria !== "true";
      },
      { timeout: 60_000 },
    )
    .toBe(true);
}

export async function confirmPreflight(page: Page): Promise<void> {
  const preflight = page.locator("umbfy-content-studio-ai-preflight-modal").first();
  await expect(preflight).toBeVisible({ timeout: 60_000 });
  await preflight.getByRole("button", { name: /continue|confirm|generate|submit/i }).first().click();
}

export async function waitForCompletedJob(page: Page): Promise<{ jobId: string; proposalId: string }> {
  const status = page.locator('[data-testid="cs-ai-job-status"]').first();
  await expect(status).toBeVisible({ timeout: 180_000 });
  await expect(page.getByText(/completed|ready for review|proposal/i).first()).toBeVisible({
    timeout: 180_000,
  });
  const jobNode = page.locator('[data-testid^="cs-ai-job-"]:not([data-testid="cs-ai-job-status"])').first();
  await expect(jobNode).toBeVisible({ timeout: 120_000 });
  const jobId = ((await jobNode.getAttribute("data-testid")) ?? "").replace("cs-ai-job-", "");
  expect(jobId).toMatch(/^[0-9a-f-]{36}$/i);

  const openProposal = page.locator('[data-testid^="cs-ai-proposal-"]').first();
  await expect(openProposal).toBeVisible({ timeout: 120_000 });
  const proposalId = ((await openProposal.getAttribute("data-testid")) ?? "").replace(
    "cs-ai-proposal-",
    "",
  );
  expect(proposalId).toMatch(/^[0-9a-f-]{36}$/i);
  return { jobId, proposalId };
}

export async function openCompletedProposal(page: Page): Promise<void> {
  const modal = page.locator("umbfy-content-studio-proposal-review-modal").first();
  if (await modal.isVisible().catch(() => false)) {
    await expect(modal).toBeVisible({ timeout: 30_000 });
    return;
  }
  const openProposal = page.locator('[data-testid^="cs-ai-proposal-"]').first();
  await expect(openProposal).toBeVisible({ timeout: 60_000 });
  await openProposal.click({ trial: true }).catch(() => undefined);
  if (await modal.isVisible().catch(() => false)) return;
  await openProposal.click();
  await expect(modal).toBeVisible({ timeout: 60_000 });
}

export async function readSelectedWebsiteKey(page: Page): Promise<string> {
  const select = page.locator('[data-testid="cs-studio-website"]').first();
  await expect(select).toBeVisible({ timeout: 60_000 });
  return (await select.inputValue()).trim();
}

export async function readSelectedCulture(page: Page): Promise<string> {
  const select = page.locator('[data-testid="cs-studio-culture"]').first();
  if (!(await select.isVisible().catch(() => false))) return "";
  return (await select.inputValue()).trim();
}

export async function readDocumentPublishedState(
  page: Page,
  contentKey: string,
): Promise<{ published: boolean; variants: Array<{ culture?: string | null; state?: string }> }> {
  const doc = await managementGet(page, `/umbraco/management/api/v1/document/${contentKey}`);
  expect(doc.status).toBe(200);
  const body = doc.json as {
    variants?: Array<{ culture?: string | null; state?: string; publishDate?: string | null }>;
  };
  const variants = body.variants ?? [];
  const published = variants.some(
    (v) => String(v.state ?? "").toLowerCase().includes("publish") || !!v.publishDate,
  );
  return { published, variants };
}

export async function ensureWebsiteSelected(page: Page): Promise<string> {
  // Open Studio and select a website without the full destination-nav matrix
  // (that matrix belongs in dedicated navigation regression, not every journey step).
  await page.goto(`${STUDIO_SECTION_PATH}/view/overview`);
  await expect(page.locator("umbfy-content-studio-section").first()).toBeVisible({
    timeout: 60_000,
  });
  const select = page.locator('[data-testid="cs-studio-website"]').first();
  await expect(select).toBeVisible({ timeout: 60_000 });
  const hint = process.env.UMBFY_CI_SITE_HINT?.trim() || "UMBFY";
  const selected = await selectStudioWebsite(page, hint);
  expect(selected).toMatch(/^[0-9a-f-]{36}$/i);
  return selected;
}

export async function runGenerateApplyRevertJourney(page: Page): Promise<{
  contentKey: string;
  proposalId: string;
  publishedBefore: boolean;
  publishedAfter: boolean;
}> {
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

  const afterApply = await readDocumentPublishedState(page, contentKey);
  expect(afterApply.published).toBe(before.published);

  const detail = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${proposalId}`,
  );
  expect(detail.status).toBe(200);
  expect((detail.json as { state: string }).state).toBe("Applied");

  await revertLastApply(page);
  await expect(page.getByText(/reverted|successful/i).first()).toBeVisible({ timeout: 60_000 });
  const afterRevert = await readDocumentPublishedState(page, contentKey);
  expect(afterRevert.published).toBe(before.published);

  return {
    contentKey,
    proposalId,
    publishedBefore: before.published,
    publishedAfter: afterRevert.published,
  };
}

export { selectStudioCulture, selectStudioWebsite, STUDIO_SECTION_PATH };
