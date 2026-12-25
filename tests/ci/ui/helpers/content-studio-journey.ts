import { expect, type Page } from "@playwright/test";
import {
  clearRememberedBearer,
  readRememberedBearer,
  rememberBearer,
  watchBackofficeToken,
} from "./backoffice";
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

const PILOT_FAKE_SEO_TITLE = "Umbraco Development | UMBFY Agency";
const PILOT_FAKE_SEO_DESCRIPTION =
  "UMBFY helps teams plan and deliver Umbraco development with clear scope, editorial-ready content, and practical SEO fields.";

/** Frontend static package manifest (App_Plugins). */
export async function assertFrontendPackageVersion(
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

/**
 * Running backend assembly version via authenticated status API
 * (IContentStudioModule → UmbfyPackageVersion.FromType).
 */
export async function assertBackendPackageVersion(
  page: Page,
  expectedVersion: string,
): Promise<void> {
  await captureBearer(page);
  const status = await managementGet(page, "/umbraco/management/api/v1/umbfy/content-studio/status");
  expect(status.status, `status API HTTP ${status.status}: ${status.text}`).toBe(200);
  const body = status.json as { packageId?: string; name?: string; version?: string };
  expect(body.packageId).toBe("UMBFY.Umbraco.ContentStudio");
  expect(
    body.version,
    `Running backend assembly must report Content Studio ${expectedVersion} (got ${body.version})`,
  ).toBe(expectedVersion);
}

/** Assert both frontend umbraco-package.json and running backend status version. */
export async function assertLoadedPackageVersion(
  page: Page,
  expectedVersion: string,
): Promise<void> {
  await assertFrontendPackageVersion(page, expectedVersion);
  await assertBackendPackageVersion(page, expectedVersion);
}

export async function captureBearer(page: Page): Promise<string> {
  const cached = readRememberedBearer(page);
  if (cached) return cached;

  watchBackofficeToken(page);
  const current = page.url();
  if (/\/umbraco\//i.test(current) && !/\/login/i.test(current)) {
    await page.reload({ waitUntil: "domcontentloaded" });
  } else {
    await page.goto(`${STUDIO_SECTION_PATH}/view/overview`);
  }
  for (let i = 0; i < 40 && !readRememberedBearer(page); i++) {
    if (i === 0 || i === 8 || i === 20) {
      await page
        .goto("/umbraco/section/content", { waitUntil: "commit", timeout: 15_000 })
        .catch(() => undefined);
    }
    await page.waitForTimeout(250);
  }
  const bearer = readRememberedBearer(page);
  expect(bearer, "Management API bearer required for persisted-state assertions").toBeTruthy();
  rememberBearer(page, bearer!);
  return bearer!;
}

export function clearBearer(page: Page): void {
  clearRememberedBearer(page);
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

export async function managementPut(
  page: Page,
  apiPath: string,
  body?: unknown,
): Promise<{ status: number; json: unknown; text: string }> {
  return managementRequest(page, "PUT", apiPath, body);
}

async function managementRequest(
  page: Page,
  method: "GET" | "POST" | "PUT",
  apiPath: string,
  body?: unknown,
): Promise<{ status: number; json: unknown; text: string }> {
  const token = await captureBearer(page);
  const url = apiPath.startsWith("/") ? apiPath : `/${apiPath}`;
  // Use in-page fetch: Playwright redacts JWTs in Node, but restores them when the
  // captured handle is passed into page.evaluate. page.request cannot use the handle.
  const response = await page.evaluate(
    async ({ method, url, token, body }) => {
      const headers: Record<string, string> = {
        Accept: "application/json",
        Authorization: `Bearer ${token}`,
      };
      if (body !== undefined) headers["Content-Type"] = "application/json";
      const r = await fetch(url, {
        method,
        headers,
        body: body === undefined ? undefined : JSON.stringify(body),
      });
      const text = await r.text();
      return { status: r.status, text };
    },
    { method, url, token, body },
  );
  const text = response.text;
  let json: unknown = null;
  try {
    json = text ? JSON.parse(text) : null;
  } catch {
    json = null;
  }
  return { status: response.status, json, text };
}

export type DocumentJson = {
  id?: string;
  values?: Array<{
    alias?: string;
    culture?: string | null;
    segment?: string | null;
    editorAlias?: string;
    value?: unknown;
  }>;
  variants?: Array<{
    culture?: string | null;
    segment?: string | null;
    name?: string;
    state?: string;
    publishDate?: string | null;
  }>;
  template?: { id?: string } | null;
};

export function valueOf(
  doc: DocumentJson | null | undefined,
  alias: string,
  culture: string | null = null,
): unknown {
  const values = doc?.values ?? [];
  const want = culture ?? null;
  const hit =
    values.find((v) => v.alias === alias && (v.culture ?? null) === want) ??
    (want !== null
      ? values.find((v) => v.alias === alias && (v.culture ?? null) === null)
      : undefined);
  return hit?.value ?? null;
}

export function publishedFingerprint(doc: DocumentJson | null | undefined) {
  return (doc?.variants ?? []).map((v) => ({
    culture: v.culture ?? null,
    state: v.state ?? null,
    name: v.name ?? null,
    publishDate: v.publishDate ?? null,
  }));
}

/** Snapshot properties that must remain untouched by SEO apply/revert. */
export function preservationSnapshot(doc: DocumentJson | null | undefined) {
  const values = doc?.values ?? [];
  const pick = (alias: string) =>
    values
      .filter((v) => v.alias === alias)
      .map((v) => ({
        culture: v.culture ?? null,
        segment: v.segment ?? null,
        value: typeof v.value === "string" ? v.value : JSON.stringify(v.value ?? null),
      }));
  return {
    navigationTitle: pick("navigationTitle"),
    blocks: pick("blocks"),
    umbracoNaviHide: pick("umbracoNaviHide"),
    pageLayout: pick("pageLayout"),
    pageHeader: pick("pageHeader"),
  };
}

export async function readDocumentJson(page: Page, contentKey: string): Promise<DocumentJson> {
  const doc = await managementGet(page, `/umbraco/management/api/v1/document/${contentKey}`);
  expect(doc.status, `document ${contentKey} HTTP ${doc.status}`).toBe(200);
  const body = doc.json as DocumentJson;
  expect(body.id?.toLowerCase()).toBe(contentKey.toLowerCase());
  return body;
}

export async function readPublishedDocumentJson(
  page: Page,
  contentKey: string,
): Promise<DocumentJson | null> {
  const doc = await managementGet(
    page,
    `/umbraco/management/api/v1/document/${contentKey}/published`,
  );
  if (doc.status === 404) return null;
  expect(doc.status, `published document ${contentKey} HTTP ${doc.status}: ${doc.text}`).toBe(200);
  return doc.json as DocumentJson;
}

export async function putDocumentPropertyValues(
  page: Page,
  doc: DocumentJson,
  updates: Array<{ alias: string; value: unknown; culture?: string | null }>,
): Promise<void> {
  expect(doc.id, "document id required for PUT").toBeTruthy();
  const values = (doc.values ?? []).map((v) => {
    const match = updates.find(
      (u) => u.alias === v.alias && (u.culture ?? null) === (v.culture ?? null),
    );
    return {
      alias: v.alias,
      culture: v.culture ?? null,
      segment: v.segment ?? null,
      editorAlias: v.editorAlias,
      value: match ? match.value : v.value,
    };
  });
  for (const update of updates) {
    if (
      !values.some(
        (v) => v.alias === update.alias && (v.culture ?? null) === (update.culture ?? null),
      )
    ) {
      values.push({
        alias: update.alias,
        culture: update.culture ?? null,
        segment: null,
        editorAlias: undefined,
        value: update.value,
      });
    }
  }
  const put = await managementPut(page, `/umbraco/management/api/v1/document/${doc.id}`, {
    variants: (doc.variants ?? []).map((v) => ({
      culture: v.culture ?? null,
      segment: v.segment ?? null,
      name: v.name,
    })),
    template: doc.template?.id ? { id: doc.template.id } : null,
    values,
  });
  expect(put.status, `PUT document failed: ${put.text}`).toBe(200);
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

  let granted = 0;
  for (const connection of preferred) {
    if (activeByConnection.has(connection.id)) {
      granted += 1;
      continue;
    }
    const grant = await managementPost(page, `/umbraco/management/api/v1/umbfy/content-studio/ai/consent`, {
      connectionId: connection.id,
      siteRootKey,
      dataCategories: DEFAULT_CONSENT_CATEGORIES,
      policyVersion: "content-studio-transmission-consent-v1",
      acknowledged: true,
    });
    // Site-scoped connections for other websites return 400 — skip those and continue.
    if (grant.status === 400) continue;
    expect([200, 201, 409]).toContain(grant.status);
    granted += 1;
  }
  expect(granted, "At least one Pilot Fake AI consent must be active for the selected site").toBeGreaterThan(0);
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
    page.getByText(/Fields linked|No clear fields on this page type|Consent given|Consent needed/i).first(),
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
  const doc = await readDocumentJson(page, contentKey);
  const variants = doc.variants ?? [];
  const published = variants.some(
    (v) => String(v.state ?? "").toLowerCase().includes("publish") || !!v.publishDate,
  );
  return { published, variants };
}

export async function ensureWebsiteSelected(page: Page): Promise<string> {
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

/** Hard-fail unless the Studio website selector exposes both pilot fixture roots. */
export async function requireTwoWebsiteFixtures(page: Page): Promise<{ siteA: string; siteB: string }> {
  const siteA = (process.env.CS_PILOT_SITE_ROOT || "").trim();
  const siteB = (process.env.CS_PILOT_SITE_ROOT_B || "").trim();
  expect(siteA, "CS_PILOT_SITE_ROOT fixture required").toMatch(/^[0-9a-f-]{36}$/i);
  expect(siteB, "CS_PILOT_SITE_ROOT_B fixture required").toMatch(/^[0-9a-f-]{36}$/i);
  expect(siteA.toLowerCase()).not.toBe(siteB.toLowerCase());

  const select = page.locator('[data-testid="cs-studio-website"]').first();
  await expect(select).toBeVisible({ timeout: 60_000 });
  const optionCount = await select.locator("option").count();
  expect(optionCount, "Studio must expose at least two websites").toBeGreaterThanOrEqual(2);

  const values: string[] = [];
  for (let i = 0; i < optionCount; i++) {
    const value = ((await select.locator("option").nth(i).getAttribute("value")) ?? "").trim();
    if (value) values.push(value.toLowerCase());
  }
  expect(values, "Site A missing from website selector").toContain(siteA.toLowerCase());
  expect(values, "Site B missing from website selector").toContain(siteB.toLowerCase());
  return { siteA, siteB };
}

/** Ensure a secondary language exists and the culture selector exposes ≥2 options. */
export async function requireMultipleCultureFixtures(page: Page): Promise<string[]> {
  await captureBearer(page);
  const langs = await managementGet(page, "/umbraco/management/api/v1/language?skip=0&take=100");
  expect(langs.status).toBe(200);
  const items =
    (langs.json as { items?: Array<{ isoCode?: string }> })?.items ??
    (Array.isArray(langs.json) ? (langs.json as Array<{ isoCode?: string }>) : []);
  const codes = items.map((l) => (l.isoCode ?? "").trim()).filter(Boolean);
  if (!codes.some((c) => c.toLowerCase() === "en-gb")) {
    const created = await managementPost(page, "/umbraco/management/api/v1/language", {
      isoCode: "en-GB",
      name: "English (United Kingdom)",
      isDefault: false,
      isMandatory: false,
      fallbackIsoCode: null,
    });
    expect([200, 201], `create en-GB failed: ${created.text}`).toContain(created.status);
    codes.push("en-GB");
  }
  expect(codes.length, "Multiple cultures required on host").toBeGreaterThanOrEqual(2);

  await page.goto(`${STUDIO_SECTION_PATH}/view/overview`);
  const cultureSelect = page.locator('[data-testid="cs-studio-culture"]').first();
  await expect(cultureSelect).toBeVisible({ timeout: 60_000 });
  const optionCount = await cultureSelect.locator("option").count();
  expect(optionCount, "Studio culture selector must expose multiple cultures").toBeGreaterThanOrEqual(
    2,
  );
  return codes;
}

type MappingSuggestion = {
  role: string;
  propertyAlias?: string;
  alreadyDecided?: boolean;
  strength?: string;
  confidence?: string;
  generationWriteCompatible?: boolean;
  propertyTypeKey?: string;
};

/** Seed + assert eligible / approved / None / ambiguous mapping fixtures. */
export async function requireDeterministicMappingFixtures(
  page: Page,
  opts: { contentTypeKey: string; contentTypeAlias?: string; siteRootKey?: string },
): Promise<{
  eligible: MappingSuggestion[];
  approved: MappingSuggestion[];
  none: MappingSuggestion[];
  ambiguous: MappingSuggestion[];
}> {
  await captureBearer(page);
  const siteRootKey = opts.siteRootKey ?? "00000000-0000-0000-0000-000000000000";
  const suggestUrl =
    `/umbraco/management/api/v1/umbfy/content-studio/mappings/suggestions` +
    `?contentTypeKey=${encodeURIComponent(opts.contentTypeKey)}` +
    `&siteRootKey=${encodeURIComponent(siteRootKey)}` +
    `&includeAlreadyDecided=true`;

  const load = async () => {
    const suggestions = await managementGet(page, suggestUrl);
    expect(suggestions.status).toBe(200);
    return (suggestions.json as MappingSuggestion[]) ?? [];
  };

  let rows = await load();
  expect(rows.length, "Mapping suggestions required").toBeGreaterThan(0);

  const strengthOf = (r: MappingSuggestion) => (r.strength ?? r.confidence ?? "").toLowerCase();
  let ambiguous = rows.filter((r) => strengthOf(r) === "ambiguous");
  expect(ambiguous.length, "Ambiguous mapping suggestions required").toBeGreaterThan(0);

  let eligible = rows.filter(
    (r) =>
      !r.alreadyDecided &&
      strengthOf(r) !== "ambiguous" &&
      r.generationWriteCompatible !== false &&
      !!r.propertyAlias,
  );

  // Promote one eligible suggestion to approved when none decided yet as Property.
  const effective = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/mappings/effective?contentTypeKey=${encodeURIComponent(opts.contentTypeKey)}&siteRootKey=${encodeURIComponent(siteRootKey)}`,
  );
  expect(effective.status).toBe(200);
  const mappings =
    ((effective.json as { mappings?: Array<{ disposition?: string; role?: string }> })?.mappings ??
      []) as Array<{ disposition?: string; role?: string }>;
  const hasApproved = mappings.some((m) => (m.disposition ?? "").toLowerCase() === "property");
  const hasNone = mappings.some((m) => (m.disposition ?? "").toLowerCase() === "none");

  if (!hasApproved) {
    expect(eligible.length, "Eligible mapping suggestion required to seed approved mapping").toBeGreaterThan(
      0,
    );
    const pick = eligible[0];
    const promote = await managementPost(
      page,
      "/umbraco/management/api/v1/umbfy/content-studio/mappings/promote",
      {
        siteRootKey,
        scopeKind: "DocumentType",
        contentTypeKey: opts.contentTypeKey,
        contentTypeAlias: opts.contentTypeAlias,
        role: pick.role,
        disposition: "Property",
        propertyAlias: pick.propertyAlias,
        propertyTypeKey: pick.propertyTypeKey,
      },
    );
    expect([200, 201], `promote failed: ${promote.text}`).toContain(promote.status);
  }

  if (!hasNone) {
    rows = await load();
    const undecided = rows.filter((r) => !r.alreadyDecided && !!r.role);
    expect(undecided.length, "Undecided role required to seed Explicit None").toBeGreaterThan(0);
    // Prefer a non-seo role so SEO generation stays write-eligible.
    const nonePick =
      undecided.find((r) => !/^seo/i.test(r.role)) ??
      undecided.find((r) => strengthOf(r) === "ambiguous") ??
      undecided[0];
    const created = await managementPost(page, "/umbraco/management/api/v1/umbfy/content-studio/mappings", {
      siteRootKey,
      scopeKind: "DocumentType",
      contentTypeKey: opts.contentTypeKey,
      contentTypeAlias: opts.contentTypeAlias,
      role: nonePick.role,
      disposition: "None",
    });
    expect([200, 201], `create None failed: ${created.text}`).toContain(created.status);
  }

  rows = await load();
  ambiguous = rows.filter((r) => strengthOf(r) === "ambiguous");
  const decided = rows.filter((r) => r.alreadyDecided);
  eligible = rows.filter(
    (r) =>
      !r.alreadyDecided &&
      strengthOf(r) !== "ambiguous" &&
      r.generationWriteCompatible !== false &&
      !!r.propertyAlias,
  );
  const approved = decided.filter((r) => strengthOf(r) !== "none");
  const none = decided.filter(
    (r) =>
      strengthOf(r) === "none" ||
      (r as { disposition?: string }).disposition?.toLowerCase() === "none",
  );

  // Re-check effective for disposition-based None/approved when suggestion strength does not encode None.
  const effectiveAfter = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/mappings/effective?contentTypeKey=${encodeURIComponent(opts.contentTypeKey)}&siteRootKey=${encodeURIComponent(siteRootKey)}`,
  );
  const mappingsAfter =
    ((effectiveAfter.json as { mappings?: Array<{ disposition?: string; role?: string }> })
      ?.mappings ?? []) as Array<{ disposition?: string; role?: string }>;
  const approvedRoles = mappingsAfter.filter((m) => (m.disposition ?? "").toLowerCase() === "property");
  const noneRoles = mappingsAfter.filter((m) => (m.disposition ?? "").toLowerCase() === "none");

  expect(ambiguous.length, "Ambiguous mapping suggestions required").toBeGreaterThan(0);
  expect(approvedRoles.length, "Existing approved mappings required").toBeGreaterThan(0);
  expect(noneRoles.length, "Explicit None decisions required").toBeGreaterThan(0);
  expect(
    eligible.length + approvedRoles.length,
    "Eligible or already-approved write mappings required",
  ).toBeGreaterThan(0);

  return {
    eligible,
    approved: approved.length ? approved : approvedRoles.map((m) => ({ role: m.role ?? "", alreadyDecided: true })),
    none: none.length ? none : noneRoles.map((m) => ({ role: m.role ?? "", alreadyDecided: true })),
    ambiguous,
  };
}

export async function loginAs(page: Page, email: string, password: string): Promise<boolean> {
  clearBearer(page);
  watchBackofficeToken(page);
  await page.goto("/umbraco/login", { waitUntil: "domcontentloaded", timeout: 120_000 });
  const username = page
    .locator("#username-input, input[name='username'], uui-input[name='username'] input, input[type='email']")
    .first();
  // Prefer attached over visible — uui login inputs can report not-visible in a fresh context.
  try {
    await username.waitFor({ state: "attached", timeout: 30_000 });
  } catch {
    return false;
  }
  await username.fill(email);
  await page
    .locator("#password-input, input[name='password'], uui-input[name='password'] input, input[type='password']")
    .first()
    .fill(password);
  await page.getByRole("button", { name: /login/i }).click().catch(async () => {
    await page.locator('uui-button[type="submit"], button[type="submit"]').first().click();
  });

  // Do not treat a transient bare /umbraco flash as authenticated — wait for a token handle.
  for (let i = 0; i < 80 && !(readRememberedBearer(page) && !/\/login/i.test(page.url())); i++) {
    if (i === 4 || i === 16 || i === 32) {
      await page
        .goto("/umbraco/section/content", { waitUntil: "commit", timeout: 15_000 })
        .catch(() => undefined);
    }
    await page.waitForTimeout(250);
  }
  return !/login/i.test(page.url()) && !!readRememberedBearer(page);
}

export async function setStudioSectionOnGroup(
  page: Page,
  groupAlias: string,
  grant: boolean,
): Promise<boolean> {
  const list = await managementGet(page, "/umbraco/management/api/v1/user-group?skip=0&take=100");
  if (list.status < 200 || list.status >= 300) return false;
  const payload = list.json as { items?: Array<{ id?: string; alias?: string }> };
  const group = payload.items?.find((g) => g.alias === groupAlias);
  if (!group?.id) return false;
  const detail = await managementGet(page, `/umbraco/management/api/v1/user-group/${group.id}`);
  if (detail.status < 200 || detail.status >= 300) return false;
  const body = detail.json as { sections?: string[]; [key: string]: unknown };
  const sections = new Set((body.sections ?? []).filter(Boolean));
  if (grant) sections.add("Umbfy.ContentStudio.Section");
  else sections.delete("Umbfy.ContentStudio.Section");
  const put = await managementPut(page, `/umbraco/management/api/v1/user-group/${group.id}`, {
    ...body,
    sections: [...sections],
  });
  return put.status >= 200 && put.status < 300;
}

export async function revokeStudioSectionFromGroup(page: Page, groupAlias: string): Promise<boolean> {
  return setStudioSectionOnGroup(page, groupAlias, false);
}

export async function grantStudioSectionToGroup(page: Page, groupAlias: string): Promise<boolean> {
  return setStudioSectionOnGroup(page, groupAlias, true);
}

export function restrictedEditorCredentials(): { email: string; password: string; groupAlias: string } {
  return {
    email: process.env.CS_M396_EDITOR_USER || process.env.UMBFY_CI_EDITOR_EMAIL || "editor@local.test",
    password:
      process.env.CS_M396_EDITOR_PASSWORD ||
      process.env.UMBFY_CI_EDITOR_PASSWORD ||
      "Editor_Val!dation_P@ss1",
    groupAlias: process.env.CS_M396_EDITOR_GROUP || "m396RestrictedEditors",
  };
}

export async function runGenerateApplyRevertJourney(page: Page): Promise<{
  contentKey: string;
  proposalId: string;
  publishedBefore: boolean;
  publishedAfter: boolean;
  draftBefore: { metaTitle: unknown; metaDescription: unknown };
  draftAfterApply: { metaTitle: unknown; metaDescription: unknown };
  draftAfterRevert: { metaTitle: unknown; metaDescription: unknown };
  publishedValuesUnchanged: boolean;
  unrelatedUnchanged: boolean;
}> {
  await openAiWorkspace(page);
  await captureBearer(page);
  const siteRootKey = await readSelectedWebsiteKey(page);
  await ensureTransmissionConsent(page, siteRootKey);
  await openAiWorkspace(page);

  const contentKey = await pickFirstContent(page);
  expect(contentKey).toMatch(/^[0-9a-f-]{36}$/i);

  // Seed distinctive draft baselines so apply/revert property changes are observable.
  const seedSuffix = `${Date.now()}`;
  const seedTitle = `M3106 baseline title ${seedSuffix}`;
  const seedDesc = `M3106 baseline description ${seedSuffix}`;
  let draftDoc = await readDocumentJson(page, contentKey);
  await putDocumentPropertyValues(page, draftDoc, [
    { alias: "metaTitle", value: seedTitle },
    { alias: "metaDescription", value: seedDesc },
  ]);
  draftDoc = await readDocumentJson(page, contentKey);
  expect(draftDoc.id?.toLowerCase()).toBe(contentKey.toLowerCase());

  const draftBefore = {
    metaTitle: valueOf(draftDoc, "metaTitle"),
    metaDescription: valueOf(draftDoc, "metaDescription"),
  };
  expect(draftBefore.metaTitle).toBe(seedTitle);
  expect(draftBefore.metaDescription).toBe(seedDesc);

  const publishedDocBefore = await readPublishedDocumentJson(page, contentKey);
  const publishedValuesBefore = publishedDocBefore
    ? {
        metaTitle: valueOf(publishedDocBefore, "metaTitle"),
        metaDescription: valueOf(publishedDocBefore, "metaDescription"),
      }
    : null;
  const publishedFingerprintBefore = publishedFingerprint(draftDoc);
  const preservedBefore = preservationSnapshot(draftDoc);
  const beforeState = await readDocumentPublishedState(page, contentKey);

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

  const detailBeforeApply = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${proposalId}`,
  );
  expect(detailBeforeApply.status).toBe(200);
  const proposal = detailBeforeApply.json as {
    contentKey: string;
    state: string;
    items: Array<{ propertyAlias: string; proposedValue?: string | null; itemState?: string }>;
  };
  expect(proposal.contentKey.toLowerCase()).toBe(contentKey.toLowerCase());

  await openCompletedProposal(page);
  await acceptVisibleProposalItems(page);
  await applyToDraft(page);
  await assertDraftNotPublishedMessaging(page);

  const afterApplyDoc = await readDocumentJson(page, contentKey);
  expect(afterApplyDoc.id?.toLowerCase()).toBe(contentKey.toLowerCase());
  const draftAfterApply = {
    metaTitle: valueOf(afterApplyDoc, "metaTitle"),
    metaDescription: valueOf(afterApplyDoc, "metaDescription"),
  };

  // Intended draft properties must change to the Fake AI proposal values (or accepted proposed text).
  const titleItem = proposal.items.find((i) => i.propertyAlias === "metaTitle");
  const descItem = proposal.items.find((i) => i.propertyAlias === "metaDescription");
  const expectedTitle = titleItem?.proposedValue || PILOT_FAKE_SEO_TITLE;
  const expectedDesc = descItem?.proposedValue || PILOT_FAKE_SEO_DESCRIPTION;
  expect(draftAfterApply.metaTitle, "draft metaTitle must change after apply").not.toBe(
    draftBefore.metaTitle,
  );
  expect(draftAfterApply.metaDescription, "draft metaDescription must change after apply").not.toBe(
    draftBefore.metaDescription,
  );
  expect(String(draftAfterApply.metaTitle)).toBe(String(expectedTitle));
  expect(String(draftAfterApply.metaDescription)).toBe(String(expectedDesc));

  const publishedDocAfterApply = await readPublishedDocumentJson(page, contentKey);
  if (publishedValuesBefore && publishedDocAfterApply) {
    expect(valueOf(publishedDocAfterApply, "metaTitle")).toEqual(publishedValuesBefore.metaTitle);
    expect(valueOf(publishedDocAfterApply, "metaDescription")).toEqual(
      publishedValuesBefore.metaDescription,
    );
  }
  expect(publishedFingerprint(afterApplyDoc)).toEqual(publishedFingerprintBefore);
  expect(preservationSnapshot(afterApplyDoc)).toEqual(preservedBefore);

  const afterApplyState = await readDocumentPublishedState(page, contentKey);
  expect(afterApplyState.published).toBe(beforeState.published);

  const detail = await managementGet(
    page,
    `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${proposalId}`,
  );
  expect(detail.status).toBe(200);
  expect((detail.json as { state: string; contentKey: string }).state).toBe("Applied");
  expect((detail.json as { contentKey: string }).contentKey.toLowerCase()).toBe(
    contentKey.toLowerCase(),
  );

  await revertLastApply(page);
  await expect(page.getByText(/reverted|successful/i).first()).toBeVisible({ timeout: 60_000 });

  const afterRevertDoc = await readDocumentJson(page, contentKey);
  expect(afterRevertDoc.id?.toLowerCase()).toBe(contentKey.toLowerCase());
  const draftAfterRevert = {
    metaTitle: valueOf(afterRevertDoc, "metaTitle"),
    metaDescription: valueOf(afterRevertDoc, "metaDescription"),
  };
  expect(draftAfterRevert.metaTitle).toBe(draftBefore.metaTitle);
  expect(draftAfterRevert.metaDescription).toBe(draftBefore.metaDescription);

  const publishedDocAfterRevert = await readPublishedDocumentJson(page, contentKey);
  if (publishedValuesBefore && publishedDocAfterRevert) {
    expect(valueOf(publishedDocAfterRevert, "metaTitle")).toEqual(publishedValuesBefore.metaTitle);
    expect(valueOf(publishedDocAfterRevert, "metaDescription")).toEqual(
      publishedValuesBefore.metaDescription,
    );
  }
  expect(publishedFingerprint(afterRevertDoc)).toEqual(publishedFingerprintBefore);
  expect(preservationSnapshot(afterRevertDoc)).toEqual(preservedBefore);

  const afterRevert = await readDocumentPublishedState(page, contentKey);
  expect(afterRevert.published).toBe(beforeState.published);

  return {
    contentKey,
    proposalId,
    publishedBefore: beforeState.published,
    publishedAfter: afterRevert.published,
    draftBefore,
    draftAfterApply,
    draftAfterRevert,
    publishedValuesUnchanged: true,
    unrelatedUnchanged: true,
  };
}

export { selectStudioCulture, selectStudioWebsite, STUDIO_SECTION_PATH };
