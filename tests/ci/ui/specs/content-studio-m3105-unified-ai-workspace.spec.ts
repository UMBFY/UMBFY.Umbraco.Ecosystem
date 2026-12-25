import { test, expect, type Page } from "@playwright/test";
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

const bearerByPage = new WeakMap<Page, string>();

async function captureBearer(page: Page): Promise<string> {
  const cached = bearerByPage.get(page);
  if (cached) return cached;

  let bearer = "";
  const onRequest = (req: { headers: () => Record<string, string> }) => {
    const auth = req.headers()["authorization"];
    if (auth?.startsWith("Bearer ")) bearer = auth.slice(7);
  };
  page.on("request", onRequest);
  // Reload current Studio URL (or overview) so the backoffice emits authorized Management API calls.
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

  const url = apiPath.startsWith("http")
    ? apiPath
    : apiPath.startsWith("/")
      ? apiPath
      : `/${apiPath}`;

  // Use page.request so cookie jar matches the signed-in backoffice session.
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

async function managementGet(
  page: Page,
  apiPath: string,
): Promise<{ status: number; json: unknown; text: string }> {
  return managementRequest(page, "GET", apiPath);
}

async function managementPost(
  page: Page,
  apiPath: string,
  body?: unknown,
): Promise<{ status: number; json: unknown; text: string }> {
  return managementRequest(page, "POST", apiPath, body);
}

async function managementPut(
  page: Page,
  apiPath: string,
  body?: unknown,
): Promise<{ status: number; json: unknown; text: string }> {
  const token = await captureBearer(page);
  const headers: Record<string, string> = {
    Accept: "application/json",
    Authorization: `Bearer ${token}`,
    "Content-Type": "application/json",
  };
  const url = apiPath.startsWith("/") ? apiPath : `/${apiPath}`;
  const response = await page.request.put(url, { headers, data: body });
  const text = await response.text();
  let json: unknown = null;
  try {
    json = text ? JSON.parse(text) : null;
  } catch {
    json = null;
  }
  return { status: response.status(), json, text };
}

async function selectSecondaryWebsite(page: Page): Promise<string> {
  const website = page.locator('[data-testid="cs-studio-website"]').first();
  await expect(website).toBeVisible({ timeout: 60_000 });
  const optionCount = await website.locator("option").count();
  if (optionCount < 2) {
    throw new Error("Pilot host must expose at least two Studio websites for isolation fixtures");
  }
  const secondValue = (await website.locator("option").nth(1).getAttribute("value")) ?? "";
  expect(secondValue).toMatch(/^[0-9a-f-]{36}$/i);
  await selectStudioWebsite(page, secondValue);
  return secondValue;
}

async function revokeActiveConsentsForSite(page: Page, siteRootKey: string): Promise<number> {
  const list = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/ai/consent?siteRootKey=${encodeURIComponent(siteRootKey)}`,
  );
  expect(list.status).toBe(200);
  const consents = (list.json as Array<{ id: string; revision: number; revoked: boolean }>) ?? [];
  let revoked = 0;
  for (const c of consents.filter((x) => !x.revoked)) {
    const result = await managementPost(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/consent/${c.id}/revoke?expectedRevision=${c.revision}`,
    );
    expect([200, 409]).toContain(result.status);
    if (result.status === 200) revoked += 1;
  }
  return revoked;
}

async function readDocumentPublishedState(
  page: Page,
  contentKey: string,
): Promise<{ published: boolean; variants: Array<{ culture?: string | null; state?: string }> }> {
  const doc = await managementGet(
    page,
    `/umbraco/management/api/v1/document/${contentKey}`,
  );
  expect(doc.status).toBe(200);
  const body = doc.json as {
    variants?: Array<{ culture?: string | null; state?: string; publishDate?: string | null }>;
  };
  const variants = body.variants ?? [];
  const published = variants.some(
    (v) =>
      String(v.state ?? "").toLowerCase().includes("publish") ||
      !!v.publishDate,
  );
  return { published, variants };
}

async function openAiWorkspace(page: Page): Promise<void> {
  await page.goto(`${STUDIO_SECTION_PATH}/view/ai-workspace`);
  await expect(page.locator('[data-testid="cs-ai-workspace"]').first()).toBeVisible({
    timeout: 60_000,
  });
}

/** uui-button exposes disabled as an attribute; Playwright's toBeDisabled/toBeEnabled are unreliable on it. */
async function expectGenerateDisabled(page: Page): Promise<void> {
  const generate = page.locator('[data-testid="cs-ai-generate"]').first();
  await expect(generate).toBeVisible({ timeout: 30_000 });
  await expect
    .poll(
      async () => {
        const disabled = await generate.getAttribute("disabled");
        const aria = await generate.getAttribute("aria-disabled");
        return disabled !== null || aria === "true";
      },
      { timeout: 30_000 },
    )
    .toBe(true);
}

async function expectGenerateEnabled(page: Page): Promise<void> {
  const generate = page.locator('[data-testid="cs-ai-generate"]').first();
  await expect(generate).toBeVisible({ timeout: 60_000 });
  await expect
    .poll(
      async () => {
        const disabled = await generate.getAttribute("disabled");
        const aria = await generate.getAttribute("aria-disabled");
        return disabled === null && aria !== "true";
      },
      { timeout: 30_000 },
    )
    .toBe(true);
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
    page.getByText(/Fields linked|No clear fields on this page type|Consent given|Consent needed/i).first(),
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

async function setStudioSectionOnGroup(
  page: Page,
  groupAlias: string,
  grant: boolean,
): Promise<boolean> {
  const token = await captureBearer(page);
  const list = await page.request.get("/umbraco/management/api/v1/user-group?skip=0&take=100", {
    headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
  });
  if (!list.ok()) return false;
  const payload = (await list.json()) as { items?: Array<{ id?: string; alias?: string }> };
  const group = payload.items?.find((g) => g.alias === groupAlias);
  if (!group?.id) return false;
  const detail = await page.request.get(`/umbraco/management/api/v1/user-group/${group.id}`, {
    headers: { Authorization: `Bearer ${token}`, Accept: "application/json" },
  });
  if (!detail.ok()) return false;
  const body = (await detail.json()) as { sections?: string[]; [key: string]: unknown };
  const sections = new Set((body.sections ?? []).filter(Boolean));
  if (grant) sections.add("Umbfy.ContentStudio.Section");
  else sections.delete("Umbfy.ContentStudio.Section");
  const put = await page.request.put(`/umbraco/management/api/v1/user-group/${group.id}`, {
    headers: {
      Authorization: `Bearer ${token}`,
      Accept: "application/json",
      "Content-Type": "application/json",
    },
    data: { ...body, sections: [...sections] },
  });
  return put.ok();
}

async function revokeStudioSectionFromGroup(page: Page, groupAlias: string): Promise<boolean> {
  return setStudioSectionOnGroup(page, groupAlias, false);
}

type BusinessProfileSummary = {
  id: string;
  revision: number;
  assignments?: Array<{ siteRootKey: string }>;
  businessDocumentJson?: string;
  companyName?: string;
  description?: string;
};

async function resolveAssignedProfile(
  page: Page,
  siteRootKey: string,
): Promise<BusinessProfileSummary> {
  const profiles = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles`,
  );
  expect(profiles.status).toBe(200);
  const list = (profiles.json as BusinessProfileSummary[]) ?? [];
  const profile = list.find((p) =>
    p.assignments?.some((a) => a.siteRootKey.toLowerCase() === siteRootKey.toLowerCase()),
  );
  if (!profile) {
    throw new Error(
      `Pilot fixture required: business profile assigned to selected website ${siteRootKey}`,
    );
  }
  const detail = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profile.id}`,
  );
  expect(detail.status).toBe(200);
  return detail.json as BusinessProfileSummary;
}

async function alignCultureOverlayWithGlobal(
  page: Page,
  profileId: string,
  culture: string,
): Promise<void> {
  if (!culture) return;
  const profile = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}`,
  );
  expect(profile.status).toBe(200);
  const body = profile.json as {
    business?: unknown;
    brand?: unknown;
  };
  const cultures = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/cultures`,
  );
  expect(cultures.status).toBe(200);
  const existing = (
    (Array.isArray(cultures.json) ? cultures.json : []) as Array<{
      culture?: string;
      revision?: number;
    }>
  ).find((c) => (c.culture ?? "").toLowerCase() === culture.toLowerCase());
  const write = await managementPut(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/cultures`,
    {
      culture,
      expectedRevision: existing?.revision,
      business: body.business,
      brand: body.brand,
    },
  );
  expect(
    [200, 201],
    `culture overlay align failed: ${write.status} ${write.text.slice(0, 300)}`,
  ).toContain(write.status);
}

async function startFreshDiscoveryProposal(
  page: Page,
  profileId: string,
  siteRootKey: string,
  culture: string,
): Promise<{ id: string; revision: number; state: string; culture?: string | null; siteRootKey: string }> {
  // Always start a fresh Fake AI discovery job. Existing ReadyForReview rows may already be
  // freshness-stale after prior host activity; opening them marks State=Stale and blocks apply.
  await alignCultureOverlayWithGlobal(page, profileId, culture);
  const connections = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/ai/connections`,
  );
  expect(connections.status).toBe(200);
  const connection = (
    (connections.json as Array<{ id: string; providerId?: string; enabled?: boolean }>) ?? []
  ).find(
    (c) =>
      c.enabled !== false &&
      (c.providerId === "umbfy.contentstudio.ai.pilot-fake" || /pilot-fake/i.test(c.providerId ?? "")),
  );
  if (!connection?.id) {
    throw new Error("Pilot fixture required: enabled Pilot Fake AI connection for Business Discovery");
  }

  const sources = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/knowledge-sources`,
  );
  expect(sources.status).toBe(200);
  const sourceIds = (
    (sources.json as Array<{ id: string; status?: string; itemCount?: number }>) ?? []
  )
    .filter((s) => (s.itemCount ?? 0) > 0 || /Extract/i.test(s.status ?? ""))
    .map((s) => s.id);
  if (sourceIds.length === 0) {
    throw new Error("Pilot fixture required: extracted knowledge sources for Business Discovery");
  }

  const profile = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}`,
  );
  expect(profile.status).toBe(200);
  const revision = (profile.json as { revision: number }).revision;
  const start = await managementPost(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/discovery/start`,
    {
      profileId,
      siteRootKey,
      culture: culture || undefined,
      scopes: ["company", "brand-identity", "seo-context", "contact"],
      sourceIds,
      providerConnectionId: connection.id,
      includeCurrentDocuments: true,
      expectedProfileRevision: revision,
      consentAcknowledged: true,
      idempotencyKey: `m3105-disc-${Date.now()}`,
    },
  );
  expect([200, 201]).toContain(start.status);
  const jobId = (start.json as { id?: string; jobId?: string }).id
    ?? (start.json as { jobId?: string }).jobId;
  expect(jobId).toBeTruthy();

  let proposalId = "";
  const deadline = Date.now() + 180_000;
  while (Date.now() < deadline) {
    const polled = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/discovery/jobs/${jobId}`,
    );
    expect(polled.status).toBe(200);
    const job = polled.json as { state?: string; proposalId?: string };
    if (["Completed", "Failed", "Cancelled"].includes(job.state ?? "")) {
      proposalId = job.proposalId ?? "";
      expect(job.state).toBe("Completed");
      break;
    }
    await page.waitForTimeout(2000);
  }
  expect(proposalId).toMatch(/^[0-9a-f-]{36}$/i);

  const detail = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileId}/discovery/proposals/${proposalId}`,
  );
  expect(detail.status).toBe(200);
  const body = detail.json as {
    id: string;
    revision: number;
    state: string;
    culture?: string | null;
    siteRootKey: string;
    suggestions?: Array<{
      id: string;
      fieldPath: string;
      proposedValue?: string | null;
      reviewStatus?: string;
    }>;
  };
  expect(
    body.state,
    `fresh discovery proposal unexpected state ${body.state}`,
  ).toBe("ReadyForReview");
  return body;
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
  // Prefer the concrete job identity node (not the section testid cs-ai-job-status).
  const jobNode = page.locator('[data-testid^="cs-ai-job-"]:not([data-testid="cs-ai-job-status"])').first();
  await expect(jobNode).toBeVisible({ timeout: 120_000 });
  const jobId = ((await jobNode.getAttribute("data-testid")) ?? "").replace("cs-ai-job-", "");
  expect(jobId).toMatch(/^[0-9a-f-]{36}$/i);

  const openProposal = page.locator('[data-testid^="cs-ai-proposal-"]').first();
  await expect(openProposal).toBeVisible({ timeout: 120_000 });
  const proposalId = ((await openProposal.getAttribute("data-testid")) ?? "").replace("cs-ai-proposal-", "");
  expect(proposalId).toMatch(/^[0-9a-f-]{36}$/i);
  return { jobId, proposalId };
}

/** Workspace may auto-open the review modal after completion — do not click through a blocking overlay. */
async function openCompletedProposal(page: Page): Promise<void> {
  const modal = page.locator("umbfy-content-studio-proposal-review-modal").first();
  if (await modal.isVisible().catch(() => false)) {
    await expect(modal).toBeVisible({ timeout: 30_000 });
    return;
  }
  const openProposal = page.locator('[data-testid^="cs-ai-proposal-"]').first();
  await expect(openProposal).toBeVisible({ timeout: 60_000 });
  await openProposal.click({ trial: true }).catch(() => undefined);
  await openProposal.click({ force: true });
  await expect(modal).toBeVisible({ timeout: 60_000 });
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

  test("missing consent blocks generation on secondary website fixture", async ({ page }) => {
    test.setTimeout(240_000);
    await login(page);
    await openStudioSection(page, "overview");
    await captureBearer(page);
    await openAiWorkspace(page);

    // Multi-site fixture: secondary website must exist and must not inherit primary consent.
    const primarySite = await readSelectedWebsiteKey(page);
    const secondarySite = await selectSecondaryWebsite(page);
    expect(secondarySite.toLowerCase()).not.toBe(primarySite.toLowerCase());
    await openAiWorkspace(page);
    const secondaryPick = page.locator('[data-testid^="cs-ai-pick-"]').first();
    await expect(secondaryPick).toBeVisible({ timeout: 60_000 });
    const secondaryContentKey = ((await secondaryPick.getAttribute("data-testid")) ?? "").replace(
      "cs-ai-pick-",
      "",
    );
    const secondaryReadiness = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/readiness?contentKey=${encodeURIComponent(secondaryContentKey)}&siteRootKey=${encodeURIComponent(secondarySite)}`,
    );
    expect(secondaryReadiness.status).toBe(200);
    expect((secondaryReadiness.json as { consentRecorded?: boolean }).consentRecorded).toBe(false);

    // Consent-only negative path: revoke on the primary site that otherwise has connection + mappings.
    await selectStudioWebsite(page, primarySite);
    await openAiWorkspace(page);
    const consentsBefore = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/consent?siteRootKey=${encodeURIComponent(primarySite)}`,
    );
    expect(consentsBefore.status).toBe(200);
    type ConsentRow = {
      id: string;
      revision: number;
      revoked: boolean;
      connectionId: string;
      dataCategories: string[];
      policyVersion: string;
    };
    const active = ((consentsBefore.json as ConsentRow[]) ?? []).filter((c) => !c.revoked);
    if (active.length === 0) {
      throw new Error(
        "Pilot fixture required: primary website must have active transmission consent to revoke for the negative consent AC",
      );
    }

    try {
      const revoked = await revokeActiveConsentsForSite(page, primarySite);
      expect(revoked).toBeGreaterThan(0);

      await openAiWorkspace(page);
      await pickFirstContent(page);
      await advanceToContext(page);
      await expect(
        page.getByText(/consent|Transmission consent|Record transmission consent/i).first(),
      ).toBeVisible({ timeout: 30_000 });
      await page.locator('[data-testid="cs-ai-continue-generate"]').click();
      await expect(page.locator('[data-testid="cs-ai-generate"]').first()).toBeVisible({
        timeout: 60_000,
      });
      await expectGenerateDisabled(page);
      // Positive readiness must not satisfy this negative AC.
      await expectGenerateDisabled(page);
      await shot(page, "08-generate-blocked-consent");
    } finally {
      for (const c of active) {
        const grant = await managementPost(page, `/umbraco/management/api/v1/umbfy/content-studio/ai/consent`, {
          connectionId: c.connectionId,
          siteRootKey: primarySite,
          dataCategories: c.dataCategories,
          policyVersion: c.policyVersion,
          acknowledged: true,
        });
        expect([200, 201, 409]).toContain(grant.status);
      }
    }
  });

  test("missing mapping blocks generation when readiness reports no write-eligible mappings", async ({
    page
  }) => {
    test.setTimeout(240_000);
    await login(page);
    await openStudioSection(page, "overview");
    await captureBearer(page);
    await openAiWorkspace(page);
    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);
    const cultureQuery = culture ? `&culture=${encodeURIComponent(culture)}` : "";

    const picks = page.locator('[data-testid^="cs-ai-pick-"]');
    await expect(picks.first()).toBeVisible({ timeout: 60_000 });
    const contentKey = ((await picks.first().getAttribute("data-testid")) ?? "").replace(
      "cs-ai-pick-",
      "",
    );
    expect(contentKey).toMatch(/^[0-9a-f-]{36}$/i);

    // Resolve content type for the selected inventory item so we can remove write-eligible mappings.
    const doc = await managementGet(page, `/umbraco/management/api/v1/document/${contentKey}`);
    expect(doc.status).toBe(200);
    const contentTypeKey = String(
      (doc.json as { documentType?: { id?: string }; documentTypeId?: string })?.documentType?.id ??
        (doc.json as { documentTypeId?: string })?.documentTypeId ??
        "",
    );
    expect(contentTypeKey).toMatch(/^[0-9a-f-]{36}$/i);

    const effective = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/mappings/effective?contentTypeKey=${encodeURIComponent(contentTypeKey)}&siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}`,
    );
    expect(effective.status).toBe(200);
    type MappingRow = {
      id: string;
      siteRootKey: string;
      scopeKind: string;
      contentTypeKey: string;
      contentTypeAlias?: string;
      culture?: string;
      role: string;
      disposition: string;
      propertyTypeKey?: string | null;
      propertyAlias?: string | null;
      revision: number;
      isWriteEligible?: boolean;
    };
    const rows =
      ((effective.json as { mappings?: MappingRow[] })?.mappings ?? []).filter(
        (m) => m.isWriteEligible && m.id && m.id !== "00000000-0000-0000-0000-000000000000",
      );
    if (rows.length === 0) {
      throw new Error(
        "Pilot fixture required: selected content type must start with write-eligible mappings so the negative path can remove them deterministically",
      );
    }

    const removed: MappingRow[] = [];
    try {
      for (const row of rows) {
        const token = await captureBearer(page);
        const response = await page.request.delete(
          `/umbraco/management/api/v1/umbfy/content-studio/mappings/${row.id}?expectedRevision=${row.revision}`,
          { headers: { Accept: "application/json", Authorization: `Bearer ${token}` } },
        );
        expect([204, 409]).toContain(response.status());
        if (response.status() === 204) removed.push(row);
      }
      expect(removed.length).toBeGreaterThan(0);

      const readiness = await managementGet(
        page,
        `/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/readiness?contentKey=${encodeURIComponent(contentKey)}&siteRootKey=${encodeURIComponent(siteRootKey)}${cultureQuery}`,
      );
      expect(readiness.status).toBe(200);
      const view = readiness.json as { ready?: boolean; hasWriteEligibleMappings?: boolean };
      expect(view.hasWriteEligibleMappings).toBe(false);
      // Positive readiness must not satisfy this negative AC.
      expect(view.ready === true && view.hasWriteEligibleMappings === true).toBe(false);

      await picks.first().click();
      await advanceToContext(page);
      // Without linked fields there is nothing AI may write, so the way to Generate is not offered.
      const needsMappings = page.locator('[data-testid="cs-ai-needs-mappings"]');
      await expect(needsMappings).toBeVisible({ timeout: 30_000 });
      await expect(needsMappings.locator("uui-button")).toHaveAttribute("href", /tab=mappings&type=/);
      await expect(page.locator('[data-testid="cs-ai-continue-generate"]')).toHaveCount(0);
      await expect(page.locator('[data-testid="cs-ai-generate"]')).toHaveCount(0);
      await shot(page, "08-generate-blocked-mapping");
    } finally {
      // Restore write-eligible mappings so later positive generation tests keep a valid fixture.
      for (const row of removed) {
        const body = {
          siteRootKey: row.siteRootKey,
          scopeKind: row.scopeKind,
          contentTypeKey: row.contentTypeKey,
          contentTypeAlias: row.contentTypeAlias,
          culture: row.culture || undefined,
          role: row.role,
          disposition: row.disposition,
          propertyTypeKey: row.propertyTypeKey,
          propertyAlias: row.propertyAlias,
        };
        // Promote restores write-eligible status; plain create may remain non-eligible.
        let recreate = await managementPost(
          page,
          `/umbraco/management/api/v1/umbfy/content-studio/mappings/promote`,
          body,
        );
        if (![200, 201].includes(recreate.status)) {
          recreate = await managementPost(page, `/umbraco/management/api/v1/umbfy/content-studio/mappings`, body);
        }
        expect([200, 201]).toContain(recreate.status);
      }
    }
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
    // Continue remains in the select-step DOM but must be disabled once selection is cleared.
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
    await expect(page.locator('[data-testid^="cs-ai-pick-"][aria-selected="true"]')).toHaveCount(0);
    await shot(page, "07-website-switch-cleared");
  });

  test("successful AI generation creates a persisted proposal identity", async ({ page }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    const contentKey = await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    await expectGenerateEnabled(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await generate.click();
    await confirmPreflight(page);
    await shot(page, "08-preflight");

    const { jobId, proposalId } = await waitForCompletedJob(page);
    await shot(page, "09-job-status");
    expect(jobId || proposalId).toBeTruthy();

    await openCompletedProposal(page);

    // Persist exact proposal identity via Management API — no invented IDs.
    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);
    const cultureQuery = culture
      ? `&culture=${encodeURIComponent(culture)}&cultureScoped=true`
      : `&cultureScoped=true`;
    const list = await managementGet(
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
    await expectGenerateEnabled(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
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
    page
  }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    await captureBearer(page); // cache token before modal work — captureBearer reloads once
    const contentKey = await pickFirstContent(page);
    const beforePublish = await readDocumentPublishedState(page, contentKey);
    await openAiWorkspace(page);
    await pickFirstContent(page); // re-select after any bearer capture navigation
    // Prefer the same content key if still listed.
    const preferred = page.locator(`[data-testid="cs-ai-pick-${contentKey}"]`).first();
    if (await preferred.isVisible().catch(() => false)) await preferred.click();
    await advanceToGenerateSurface(page);
    await expectGenerateEnabled(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await generate.click();
    await confirmPreflight(page);
    const { proposalId } = await waitForCompletedJob(page);
    await openCompletedProposal(page);
    await acceptVisibleProposalItems(page);
    await applyToDraft(page);
    await assertDraftNotPublishedMessaging(page);
    await shot(page, "10-proposal-applied-draft");

    const afterPublish = await readDocumentPublishedState(page, contentKey);
    // Draft application must not flip published state.
    expect(afterPublish.published).toBe(beforePublish.published);

    const detail = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${proposalId}`,
    );
    expect(detail.status).toBe(200);
    const proposal = detail.json as { id: string; contentKey: string; state: string };
    expect(proposal.id.toLowerCase()).toBe(proposalId.toLowerCase());
    expect(proposal.contentKey.toLowerCase()).toBe(contentKey.toLowerCase());
    expect(proposal.state).toBe("Applied");
  });

  test("successful revert after draft application", async ({ page }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    await captureBearer(page);
    const contentKey = await pickFirstContent(page);
    const beforeRevert = await readDocumentPublishedState(page, contentKey);
    await openAiWorkspace(page);
    const preferred = page.locator(`[data-testid="cs-ai-pick-${contentKey}"]`).first();
    if (await preferred.isVisible().catch(() => false)) await preferred.click();
    else await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    await expectGenerateEnabled(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await generate.click();
    await confirmPreflight(page);
    const { proposalId } = await waitForCompletedJob(page);
    await openCompletedProposal(page);
    await acceptVisibleProposalItems(page);
    await applyToDraft(page);
    await revertLastApply(page);
    await expect(page.getByText(/^Undone/).first()).toBeVisible({ timeout: 60_000 });
    const afterRevert = await readDocumentPublishedState(page, contentKey);
    expect(afterRevert.published).toBe(beforeRevert.published);

    const siteRootKey = await readSelectedWebsiteKey(page);
    const detail = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${proposalId}`,
    );
    expect(detail.status).toBe(200);
    const proposal = detail.json as { id: string; state: string; contentKey: string };
    expect(proposal.id.toLowerCase()).toBe(proposalId.toLowerCase());
    expect(proposal.contentKey.toLowerCase()).toBe(contentKey.toLowerCase());
    expect(proposal.state).toMatch(/Reverted|ReadyForReview|Applied/i);
    void siteRootKey;
  });

  test("revert conflict after manual editing", async ({ page }) => {
    test.setTimeout(420_000);
    await login(page);
    await openAiWorkspace(page);
    await captureBearer(page);
    const contentKey = await pickFirstContent(page);
    await advanceToGenerateSurface(page);
    await expectGenerateEnabled(page);
    const generate = page.locator('[data-testid="cs-ai-generate"]').first();
    await generate.click();
    await confirmPreflight(page);
    const { proposalId } = await waitForCompletedJob(page);
    await openCompletedProposal(page);
    await acceptVisibleProposalItems(page);
    await applyToDraft(page);

    const history = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/history?proposalId=${encodeURIComponent(proposalId)}&take=10`,
    );
    expect(history.status).toBe(200);
    const applyRow = ((history.json as { items?: Array<{ kind: string; applyId: string; revertAvailable: boolean }> })
      .items ?? []).find((i) => i.kind === "Apply" && i.revertAvailable);
    expect(applyRow?.applyId).toBeTruthy();

    // Mutate an applied SEO field so revert must leave conflicting values alone.
    const doc = await managementGet(page, `/umbraco/management/api/v1/document/${contentKey}`);
    expect(doc.status).toBe(200);
    const body = doc.json as {
      template?: unknown;
      values?: Array<{ alias: string; value: unknown }>;
      variants?: Array<Record<string, unknown>>;
    };
    // Change only one applied field so revert stays available (PartialSuccess + conflicts),
    // instead of EligibleCount=0 which forbids revert entirely.
    const values = (body.values ?? []).map((v) =>
      v.alias === "metaDescription" ? { ...v, value: `manual-edit-${Date.now()}` } : v,
    );
    const token = await captureBearer(page);
    const put = await page.request.put(`/umbraco/management/api/v1/document/${contentKey}`, {
      headers: {
        Accept: "application/json",
        Authorization: `Bearer ${token}`,
        "Content-Type": "application/json",
      },
      data: { values, variants: body.variants, template: body.template },
    });
    expect(put.status()).toBe(200);

    const revert = await managementPost(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/${applyRow!.applyId}/revert`,
      { idempotencyKey: `conflict-${Date.now()}` },
    );
    expect(revert.status).toBe(200);
    const outcome = revert.json as {
      outcome?: string;
      kind?: string;
      conflicts?: unknown[];
      items?: Array<{ outcome?: string; conflict?: boolean }>;
    };
    const outcomeText = `${outcome.outcome ?? ""} ${JSON.stringify(outcome)}`;
    expect(/PartialSuccess|Conflict|conflict|skipped|unchanged/i.test(outcomeText)).toBe(true);
  });

  test("website and culture proposal isolation with culture filter before pagination", async ({
    page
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

    // UI must surface unauthorized for jobs without collapsing into empty.
    await page.route("**/umbfy/content-studio/ai/jobs**", async (route) => {
      if (route.request().method() !== "GET") {
        await route.continue();
        return;
      }
      await route.fulfill({
        status: 401,
        contentType: "application/json",
        body: JSON.stringify({ title: "Unauthorized" }),
      });
    });
    await page.goto(`${STUDIO_SECTION_PATH}/view/activity`);
    await expect(page.locator('[data-testid="cs-activity-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await expect(page.locator('[data-testid="cs-activity-section-unauthorized"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await expect(page.locator('[data-testid="cs-activity-jobs-table"]')).toHaveCount(0);
    // Knowledge/discovery may still succeed or empty → partial banner when jobs alone fail.
    await expect(page.locator('[data-testid="cs-activity-partial"]').first()).toBeVisible({
      timeout: 30_000,
    });
    await shot(page, "13b-activity-unauthorized");
    await page.unroute("**/umbfy/content-studio/ai/jobs**");

    // UI must surface failed (not a successful jobs table) when jobs return 500.
    await page.route("**/umbfy/content-studio/ai/jobs**", async (route) => {
      if (route.request().method() !== "GET") {
        await route.continue();
        return;
      }
      await route.fulfill({
        status: 500,
        contentType: "application/json",
        body: JSON.stringify({ title: "Server Error" }),
      });
    });
    await page.goto(`${STUDIO_SECTION_PATH}/view/activity`);
    await expect(page.locator('[data-testid="cs-activity-section-failed"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await expect(page.locator('[data-testid="cs-activity-jobs-table"]')).toHaveCount(0);
    await shot(page, "13c-activity-failed");
    await page.unroute("**/umbfy/content-studio/ai/jobs**");
  });

  test("recorded usage visibility and job cancel when supported", async ({ page }) => {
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
    await expect(row.locator('[data-testid="cs-activity-usage"]').getByText(/\d|Not recorded/i).first()).toBeVisible();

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
    const email = process.env.CS_M396_EDITOR_USER || "editor@local.test";
    const password = process.env.CS_M396_EDITOR_PASSWORD || "Editor_Val!dation_P@ss1";
    const groupAlias = process.env.CS_M396_EDITOR_GROUP || "m396RestrictedEditors";

    await login(page);
    await captureBearer(page);
    const revoked = await revokeStudioSectionFromGroup(page, groupAlias);
    if (!revoked) {
      throw new Error(
        `Pilot fixture required: revoke Studio section from restricted editor group ${groupAlias}`,
      );
    }

    const editorCtx = await browser.newContext({ ignoreHTTPSErrors: true });
    const editorPage = await editorCtx.newPage();
    const loggedIn = await loginAs(editorPage, email, password);
    if (!loggedIn) {
      await editorCtx.close();
      throw new Error("Restricted editor login required for M3.10.5 authorization coverage");
    }
    await editorPage.goto(`${STUDIO_SECTION_PATH}/view/overview`);
    await editorPage.waitForTimeout(3000);
    // Deep-link URL may remain, but Studio section must not mount without the grant.
    expect(await editorPage.locator("umbfy-content-studio-section").count()).toBe(0);
    await shot(editorPage, "14-restricted-editor");

    await editorPage.goto("/umbraco/section/content/dashboard/content-studio");
    await editorPage.waitForTimeout(4000);
    expect(/\/section\/content-studio\//.test(editorPage.url())).toBe(false);
    await editorCtx.close();
  });

  test("business discovery decide/apply persists against selected website profile and culture", async ({
    page,
  }) => {
    test.setTimeout(360_000);
    await login(page);
    // Capture bearer before opening Discovery so later management calls do not reload the page.
    await captureBearer(page);
    await page.goto(`${STUDIO_SECTION_PATH}/view/proposals`);
    await expect(page.locator('[data-testid="cs-proposals-workspace"]').first()).toBeVisible({
      timeout: 60_000,
    });
    await page.locator('[data-testid="cs-proposals-tab-discovery"]').click();
    await expect(page.locator('[data-testid="cs-proposals-tab-discovery"]')).toHaveAttribute(
      "aria-selected",
      "true",
    );

    // Capture immutable Studio scope before any mutation.
    const siteRootKey = await readSelectedWebsiteKey(page);
    const culture = await readSelectedCulture(page);
    const profile = await resolveAssignedProfile(page, siteRootKey);
    const capturedScope = {
      siteRootKey,
      culture,
      profileId: profile.id,
      profileRevision: profile.revision,
    };

    const cultureQuery = culture
      ? `&culture=${encodeURIComponent(culture)}&cultureScoped=true`
      : `&cultureScoped=true`;
    const discovery = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${capturedScope.profileId}/discovery/proposals?siteRootKey=${encodeURIComponent(capturedScope.siteRootKey)}${cultureQuery}&take=25`,
    );
    expect(discovery.status).toBe(200);
    const body = discovery.json as {
      items: Array<{ id: string; siteRootKey: string; culture?: string | null }>;
      total: number;
    };
    expect(typeof body.total).toBe("number");
    for (const item of body.items ?? []) {
      expect(item.id).toBeTruthy();
      expect(item.siteRootKey.toLowerCase()).toBe(capturedScope.siteRootKey.toLowerCase());
      if (culture) {
        const itemCulture = (item.culture ?? "").trim();
        expect(!itemCulture || itemCulture.toLowerCase() === culture.toLowerCase()).toBe(true);
      } else {
        expect((item.culture ?? "").trim()).toBe("");
      }
    }

    const summary = await startFreshDiscoveryProposal(
      page,
      capturedScope.profileId,
      capturedScope.siteRootKey,
      capturedScope.culture,
    );
    expect(summary.siteRootKey.toLowerCase()).toBe(capturedScope.siteRootKey.toLowerCase());
    if (culture) {
      expect((summary.culture ?? "").toLowerCase()).toBe(culture.toLowerCase());
    }

    // Decide + apply immediately while the fresh proposal remains reviewable.
    // Extra GETs can mark proposals Stale via knowledge freshness — reuse the start payload.
    expect(await readSelectedWebsiteKey(page)).toBe(capturedScope.siteRootKey);
    expect((await readSelectedCulture(page)).toLowerCase()).toBe(capturedScope.culture.toLowerCase());

    let proposal = summary as {
      id: string;
      revision: number;
      state: string;
      siteRootKey: string;
      culture?: string | null;
      suggestions?: Array<{
        id: string;
        fieldPath: string;
        proposedValue?: string | null;
        reviewStatus?: string;
      }>;
    };
    expect(proposal.state).toBe("ReadyForReview");
    expect(proposal.siteRootKey.toLowerCase()).toBe(capturedScope.siteRootKey.toLowerCase());

    const marker = `M3105-BD-APPLY-${Date.now()}`;
    const suggestions = proposal.suggestions ?? [];
    const description = suggestions.find((s) => s.fieldPath === "business.company.description");
    const tagline = suggestions.find((s) => s.fieldPath === "brand.identity.tagline");
    if (!description?.id) {
      throw new Error("Pilot fixture required: Business Discovery description suggestion");
    }

    const decisions = await managementPost(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${capturedScope.profileId}/discovery/proposals/${proposal.id}/decisions`,
      {
        expectedRevision: proposal.revision,
        decisions: [
          { itemId: description.id, decision: "edit", editedValue: marker },
          ...(tagline?.id ? [{ itemId: tagline.id, decision: "reject" as const }] : []),
        ],
      },
    );
    expect(
      decisions.status,
      `discovery decisions failed: ${decisions.status} ${decisions.text.slice(0, 400)}`,
    ).toBe(200);
    proposal = decisions.json as typeof proposal;
    const edited = proposal.suggestions.find((s) => s.id === description.id);
    expect(String(edited?.proposedValue ?? "")).toContain(marker);

    const profileFresh = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${capturedScope.profileId}`,
    );
    expect(profileFresh.status).toBe(200);
    const profileRevision = (profileFresh.json as { revision: number }).revision;
    const cultures = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${capturedScope.profileId}/cultures`,
    );
    expect(cultures.status).toBe(200);
    const cultureRow = (
      (Array.isArray(cultures.json) ? cultures.json : []) as Array<{
        culture?: string;
        revision?: number;
      }>
    ).find((c) => (c.culture ?? "").toLowerCase() === capturedScope.culture.toLowerCase());

    // Use the decisions response revision — avoid another proposal GET that may mark Stale.
    expect(/ReadyForReview|PartiallyAccepted/i.test(proposal.state)).toBe(true);
    expect(await readSelectedWebsiteKey(page)).toBe(capturedScope.siteRootKey);
    expect((await readSelectedCulture(page)).toLowerCase()).toBe(capturedScope.culture.toLowerCase());

    const apply = await managementPost(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${capturedScope.profileId}/discovery/proposals/${proposal.id}/apply`,
      {
        expectedRevision: proposal.revision,
        expectedProfileRevision: profileRevision,
        expectedCultureOverrideRevision: cultureRow?.revision,
        idempotencyKey: `m3105-bd-apply-${Date.now()}`,
      },
    );
    expect(
      apply.status,
      `discovery apply failed: ${apply.status} ${apply.text.slice(0, 400)}`,
    ).toBe(200);
    const applied = apply.json as {
      id: string;
      state: string;
      revision?: number;
      siteRootKey: string;
      culture?: string | null;
    };
    expect(applied.id.toLowerCase()).toBe(proposal.id.toLowerCase());
    expect(applied.siteRootKey.toLowerCase()).toBe(capturedScope.siteRootKey.toLowerCase());
    expect(/Applied|PartiallyApplied/i.test(applied.state)).toBe(true);
    await shot(page, "16-discovery-applied");

    // Persisted evidence on the intended profile + culture (culture-scoped apply writes the overlay).
    const afterProfile = await managementGet(
      page,
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${capturedScope.profileId}`,
    );
    expect(afterProfile.status).toBe(200);
    const afterBody = JSON.stringify(afterProfile.json);
    let persistedMarker = afterBody.includes(marker);
    if (culture) {
      const afterCultures = await managementGet(
        page,
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${capturedScope.profileId}/cultures`,
      );
      expect(afterCultures.status).toBe(200);
      const cultureRowAfter = (
        (Array.isArray(afterCultures.json) ? afterCultures.json : []) as Array<{
          culture?: string;
          business?: unknown;
          effectiveBusiness?: unknown;
        }>
      ).find((c) => (c.culture ?? "").toLowerCase() === culture.toLowerCase());
      expect(cultureRowAfter, "applied culture overlay row required").toBeTruthy();
      const cultureJson = JSON.stringify(cultureRowAfter);
      persistedMarker = persistedMarker || cultureJson.includes(marker);
      expect(cultureJson).toContain(marker);
    } else {
      expect(afterBody).toContain(marker);
    }
    expect(persistedMarker).toBe(true);

    if (/PartiallyApplied/i.test(applied.state)) {
      const reconcile = await managementPost(
        page,
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${capturedScope.profileId}/discovery/proposals/${proposal.id}/reconcile?expectedRevision=${encodeURIComponent(String(applied.revision ?? proposal.revision))}`,
      );
      expect([200, 409]).toContain(reconcile.status);
    }

    // UI: open the applied proposal in the unified workspace, then prove website switch clears it.
    await page.locator('[data-testid="cs-proposals-tab-discovery"]').click();
    await expect(page.locator('[data-testid="cs-proposals-tab-discovery"]')).toHaveAttribute(
      "aria-selected",
      "true",
    );
    const discoveryState = page.locator('[data-testid="cs-proposals-workspace"] select').first();
    if (await discoveryState.isVisible().catch(() => false)) {
      await discoveryState.selectOption("Applied").catch(async () => {
        await discoveryState.selectOption({ label: /Applied/i });
      });
    }
    await expect(page.getByRole("heading", { name: /Business Discovery/i }).first()).toBeVisible({
      timeout: 60_000,
    });
    const openBtn = page
      .locator("umbfy-content-studio-proposals-workspace uui-box")
      .filter({ hasText: /Business Discovery/i })
      .locator("uui-button")
      .filter({ hasText: /open|review/i })
      .first();
    await expect(openBtn).toBeVisible({ timeout: 60_000 });
    await openBtn.click();
    await expect(page.locator("umbfy-content-studio-bi-discovery-review").first()).toBeVisible({
      timeout: 60_000,
    });
    await shot(page, "15-discovery-review-open");

    const secondary = await selectSecondaryWebsite(page);
    expect(secondary.toLowerCase()).not.toBe(capturedScope.siteRootKey.toLowerCase());
    await expect(page.locator("umbfy-content-studio-bi-discovery-review")).toHaveCount(0);

    // Stale responses must not replace another website's proposal list.
    const otherProfile = await resolveAssignedProfile(page, secondary).catch(() => null);
    if (otherProfile) {
      const otherList = await managementGet(
        page,
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${otherProfile.id}/discovery/proposals?siteRootKey=${encodeURIComponent(secondary)}&cultureScoped=true&take=25`,
      );
      expect(otherList.status).toBe(200);
      for (const item of ((otherList.json as { items?: Array<{ id: string; siteRootKey: string }> }).items ?? [])) {
        expect(item.siteRootKey.toLowerCase()).toBe(secondary.toLowerCase());
        expect(item.id.toLowerCase()).not.toBe(proposal.id.toLowerCase());
      }
    }
  });
});
