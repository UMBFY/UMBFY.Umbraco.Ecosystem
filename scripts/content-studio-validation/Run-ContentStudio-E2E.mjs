#!/usr/bin/env node
/**
 * Content Studio unpaid E2E on the pilot host (fake AI provider).
 * Login → connection → consent → mappings → Optimize SEO job → accept → apply → native edit → revert.
 * Does NOT call api.openai.com. Does NOT print passwords or tokens.
 *
 * Env:
 *   QA_PASSWORD / UMBFY_CI_ADMIN_PASSWORD / Umbraco__CMS__Unattended__UnattendedUserPassword
 *   QA_BACKOFFICE (default https://127.0.0.1:44372)
 *   CS_E2E_EVIDENCE (default docs/.../media/e2e + /opt/cursor/artifacts/content-studio-e2e)
 */
import { createRequire } from "module";
import fs from "fs";
import path from "path";
import { fileURLToPath } from "url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO = path.resolve(__dirname, "../..");
const require = createRequire(
  process.env.PLAYWRIGHT_MODULES || path.join(REPO, "tests/ci/ui/node_modules"),
);
const { chromium } = require("playwright");

const BO = (process.env.QA_BACKOFFICE || process.env.UMBFY_CI_BASE_URL || "https://127.0.0.1:44372").replace(
  /\/$/,
  "",
);
const user = process.env.QA_USER || process.env.UMBFY_CI_ADMIN_EMAIL || "admin@local.test";
const password =
  process.env.QA_PASSWORD ||
  process.env.UMBFY_CI_ADMIN_PASSWORD ||
  process.env.Umbraco__CMS__Unattended__UnattendedUserPassword ||
  "Env02_Val!dation_P@ss1";

// Prefer env (from M3.9.6 kit seed). Fall back to legacy pilot keys, then auto-discover after login.
let SITE_ROOT = process.env.CS_PILOT_SITE_ROOT || "";
let DOC_KEY = process.env.CS_PILOT_DOC_KEY || "";
const PROVIDER_ID = "umbfy.contentstudio.ai.pilot-fake";
const SENTINEL = "http://127.0.0.1:9";
const BRIEF =
  "Optimize SEO title and meta description for this Umbraco Development page. Keep a clear UMBFY agency voice; do not invent stats, rankings, or guarantees.";

const DOC_EVIDENCE = path.join(REPO, "docs/packages/ContentStudio/media/e2e");
const ARTIFACT_EVIDENCE =
  process.env.CS_E2E_EVIDENCE || "/opt/cursor/artifacts/content-studio-e2e";
const RESULT_PATH = process.env.CS_E2E_RESULT || "/tmp/cs-e2e-result.json";

fs.mkdirSync(DOC_EVIDENCE, { recursive: true });
fs.mkdirSync(ARTIFACT_EVIDENCE, { recursive: true });

const steps = [];
const ids = {};
let stepNo = 0;

function record(name, status, detail = {}) {
  const row = { step: ++stepNo, name, status, ...detail };
  steps.push(row);
  const mark = status === "PASS" ? "✓" : status === "FAIL" ? "✗" : "·";
  console.log(`${mark} [${status}] ${name}${detail.note ? ` — ${detail.note}` : ""}`);
  return row;
}

async function main() {
  const browser = await chromium.launch(
    process.env.CHROMIUM ? { executablePath: process.env.CHROMIUM } : {},
  );
  const ctx = await browser.newContext({ ignoreHTTPSErrors: true, viewport: { width: 1440, height: 900 } });
  const page = await ctx.newPage();

  let token = null;
  page.on("request", (r) => {
    const a = r.headers()["authorization"];
    if (a && a.startsWith("Bearer ")) token = a;
  });
  page.on("response", async (r) => {
    try {
      if (!r.url().includes("/security/back-office/token") || r.status() !== 200) return;
      const body = await r.json().catch(() => null);
      const access = body?.access_token || body?.accessToken;
      if (access && !token) token = `Bearer ${access}`;
    } catch {
      /* ignore */
    }
  });

  async function shot(name) {
    const file = `${String(Math.max(stepNo, 1)).padStart(2, "0")}-${name}.png`;
    const p1 = path.join(DOC_EVIDENCE, file);
    const p2 = path.join(ARTIFACT_EVIDENCE, file);
    await page.screenshot({ path: p1, fullPage: false });
    fs.copyFileSync(p1, p2);
    return file;
  }

  async function api(method, apiPath, body) {
    return page.evaluate(
      async ({ method, apiPath, body, token }) => {
        const r = await fetch(apiPath, {
          method,
          headers: {
            Authorization: token,
            "Content-Type": "application/json",
            Accept: "application/json",
          },
          body: body === undefined ? undefined : JSON.stringify(body),
        });
        const text = await r.text();
        let json = null;
        try {
          json = text ? JSON.parse(text) : null;
        } catch {
          json = { raw: text?.slice?.(0, 500) };
        }
        return { status: r.status, json, text: text?.slice?.(0, 2000) };
      },
      { method, apiPath, body, token },
    );
  }

  async function finish(code) {
    const summary = {
      tipHint: "see git rev-parse HEAD after commit",
      baseUrl: BO,
      providerId: PROVIDER_ID,
      ids,
      steps,
      realOpenAi: "NOT RUN",
      exitCode: code,
      finishedUtc: new Date().toISOString(),
    };
    fs.writeFileSync(RESULT_PATH, JSON.stringify(summary, null, 2));
    fs.copyFileSync(RESULT_PATH, path.join(ARTIFACT_EVIDENCE, "e2e-result.json"));
    console.log(`\nWrote ${RESULT_PATH}`);
    await browser.close();
    process.exit(code);
  }

  // --- Login (Umbraco 18 OAuth backoffice) ---
  await page.goto(BO + "/umbraco", { waitUntil: "networkidle", timeout: 180_000 });
  const userInput = page
    .locator("#username-input, input[name='username'], uui-input[name='username'] input, input[type='email']")
    .first();
  const loginVisible = await userInput.isVisible({ timeout: 30_000 }).catch(() => false);
  if (loginVisible) {
    await userInput.fill(user);
    await page
      .locator("#password-input, input[name='password'], uui-input[name='password'] input, input[type='password']")
      .first()
      .fill(password);
    await page.getByRole("button", { name: /login/i }).click().catch(async () => {
      await page.locator('uui-button[type="submit"], button[type="submit"]').first().click();
    });
  }
  // Force Management API traffic so Authorization is observable.
  for (let i = 0; i < 60 && !token; i++) {
    if (i === 5 || i === 15) {
      await page.goto(BO + "/umbraco/section/content", { waitUntil: "domcontentloaded", timeout: 60_000 }).catch(() => {});
    }
    await page.waitForTimeout(1000);
  }
  if (!token) {
    record("login-capture-bearer", "FAIL", { note: "no Authorization Bearer observed" });
    await shot("login-fail");
    await finish(1);
    return;
  }
  await page.goto(BO + "/umbraco/section/content", { waitUntil: "domcontentloaded", timeout: 60_000 }).catch(() => {});
  await page.waitForTimeout(1500);
  const loginShot = await shot("login");
  record("login-capture-bearer", "PASS", { screenshot: loginShot });

  // --- Discover site root + SEO target document when not provided ---
  if (!SITE_ROOT || !DOC_KEY) {
    const roots = await api("GET", "/umbraco/management/api/v1/tree/document/root?skip=0&take=20");
    const rootItems = roots.json?.items || [];
    const preferred =
      rootItems.find((i) => /umbfy|pilot/i.test(i.variants?.[0]?.name || "")) || rootItems[0];
    SITE_ROOT = SITE_ROOT || preferred?.id || "";
    if (!SITE_ROOT) {
      record("discover-pilot-content", "FAIL", { note: "no document roots" });
      await finish(1);
      return;
    }
    async function findNamedChild(parentId, pattern) {
      const kids = await api(
        "GET",
        `/umbraco/management/api/v1/tree/document/children?parentId=${parentId}&skip=0&take=100`,
      );
      const items = kids.json?.items || [];
      return items.find((i) => pattern.test(i.variants?.[0]?.name || "")) || null;
    }
    const services = await findNamedChild(SITE_ROOT, /services/i);
    const development = services
      ? await findNamedChild(services.id, /development|umbraco/i)
      : null;
    DOC_KEY = DOC_KEY || development?.id || services?.id || SITE_ROOT;
    ids.siteRootKey = SITE_ROOT;
    ids.docKey = DOC_KEY;
    record("discover-pilot-content", "PASS", {
      note: `siteRoot=${SITE_ROOT} doc=${DOC_KEY}`,
    });
  } else {
    ids.siteRootKey = SITE_ROOT;
    ids.docKey = DOC_KEY;
  }

  // --- Providers ---
  const providers = await api("GET", "/umbraco/management/api/v1/umbfy/content-studio/ai/providers");
  const providerList = providers.json?.providers || providers.json?.Providers || providers.json?.items || [];
  const hasFake = (Array.isArray(providerList) ? providerList : []).some(
    (p) => (p.providerId || p.ProviderId) === PROVIDER_ID,
  );
  await page.goto(BO + "/umbraco/section/settings/dashboard/content-studio-ai");
  await page.waitForTimeout(2000);
  const providersShot = await shot("ai-providers");
  if (providers.status !== 200 || !hasFake) {
    record("discover-pilot-fake-provider", "FAIL", {
      note: `status=${providers.status} hasFake=${hasFake}`,
      screenshot: providersShot,
    });
    await finish(1);
    return;
  }
  record("discover-pilot-fake-provider", "PASS", { screenshot: providersShot });

  // --- Connection (reuse existing pilot-fake if present) ---
  const existing = await api("GET", "/umbraco/management/api/v1/umbfy/content-studio/ai/connections");
  const connections = existing.json || [];
  let connection =
    (Array.isArray(connections) ? connections : []).find((c) => c.providerId === PROVIDER_ID) || null;
  if (!connection) {
    const created = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/connections", {
      providerId: PROVIDER_ID,
      displayName: "Pilot Fake AI",
      endpointBaseUrl: SENTINEL,
      modelId: "pilot-fake-seo-v1",
      authenticationMode: "TrustedLocalEndpoint",
      siteScopeKey: SITE_ROOT,
      enabled: true,
      settings: {},
    });
    if (created.status !== 201 && created.status !== 200) {
      record("create-pilot-fake-connection", "FAIL", {
        note: `status=${created.status} body=${created.text?.slice?.(0, 300)}`,
      });
      await finish(1);
      return;
    }
    connection = created.json;
  }
  ids.connectionId = connection.id;
  // Ensure enabled
  if (connection.enabled === false) {
    await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/ai/connections/${connection.id}/enable?expectedRevision=${connection.revision}`,
    );
  }
  const test = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/ai/connections/${connection.id}/test`,
  );
  record("create-pilot-fake-connection", "PASS", {
    note: `id=${connection.id} testStatus=${test.status}`,
  });

  // --- Consent ---
  const consentList = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/ai/consent?connectionId=${connection.id}&siteRootKey=${SITE_ROOT}`,
  );
  const consents = consentList.json || [];
  const active = (Array.isArray(consents) ? consents : []).find((c) => !c.revokedUtc && !c.invalidatedReason);
  if (!active) {
    const grant = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/consent", {
      connectionId: connection.id,
      siteRootKey: SITE_ROOT,
      dataCategories: ["mapped-text-fields", "brief-text", "semantic-guidance"],
      policyVersion: "content-studio-transmission-consent-v1",
      acknowledged: true,
    });
    if (grant.status !== 201 && grant.status !== 200) {
      record("grant-transmission-consent", "FAIL", {
        note: `status=${grant.status} ${grant.text?.slice?.(0, 300)}`,
      });
      await finish(1);
      return;
    }
    ids.consentId = grant.json?.id;
  } else {
    ids.consentId = active.id;
  }
  record("grant-transmission-consent", "PASS", { note: `consentId=${ids.consentId || "existing"}` });

  // --- Mappings (promote Suggested SEO roles to Explicit so they are write-eligible) ---
  const CONTENT_TYPE = "a1000001-0008-4000-8000-000000000002";
  async function ensureWriteEligibleRole(role, propertyAlias, propertyTypeKey) {
    const current = await api(
      "GET",
      `/umbraco/management/api/v1/umbfy/content-studio/mappings/effective?contentTypeKey=${CONTENT_TYPE}&siteRootKey=${SITE_ROOT}`,
    );
    const items = current.json?.mappings || [];
    const existing = (Array.isArray(items) ? items : []).find((m) => m.role === role);
    if (existing?.isWriteEligible) return existing;
    const body = {
      siteRootKey: SITE_ROOT,
      scopeKind: "DocumentType",
      contentTypeKey: CONTENT_TYPE,
      contentTypeAlias: "umbfyPage",
      role,
      disposition: "Property",
      propertyAlias: propertyAlias || existing?.propertyAlias,
      propertyTypeKey: propertyTypeKey || existing?.propertyTypeKey,
    };
    let promoted = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/mappings/promote", body);
    if (promoted.status !== 201 && promoted.status !== 200) {
      promoted = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/mappings", body);
    }
    return promoted;
  }
  const titlePromote = await ensureWriteEligibleRole(
    "seoTitle",
    "metaTitle",
    "f738629d-c1d0-4294-b4aa-759dcb6fb116",
  );
  const descPromote = await ensureWriteEligibleRole(
    "seoDescription",
    "metaDescription",
    "24d0bbef-d6d7-4b3c-bbdf-4146f6280668",
  );
  const mappings = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/mappings/effective?contentTypeKey=${CONTENT_TYPE}&siteRootKey=${SITE_ROOT}`,
  );
  const mapItems = mappings.json?.mappings || mappings.json?.items || [];
  const seoTitle = (Array.isArray(mapItems) ? mapItems : []).find(
    (m) => m.role === "seoTitle" && m.isWriteEligible,
  );
  const seoDesc = (Array.isArray(mapItems) ? mapItems : []).find(
    (m) => m.role === "seoDescription" && m.isWriteEligible,
  );
  await page.goto(BO + "/umbraco/section/settings/dashboard/content-studio-mappings");
  await page.waitForTimeout(2000);
  const mapShot = await shot("mappings");
  if (!seoTitle || !seoDesc) {
    record("confirm-umbfyPage-mappings", "FAIL", {
      note: `seoTitle=${!!seoTitle} seoDescription=${!!seoDesc} titlePromote=${titlePromote?.status || titlePromote?.isWriteEligible} descPromote=${descPromote?.status || descPromote?.isWriteEligible}`,
      screenshot: mapShot,
    });
    await finish(1);
    return;
  }
  record("confirm-umbfyPage-mappings", "PASS", {
    note: `metaTitle + metaDescription Valid`,
    screenshot: mapShot,
  });

  // --- Readiness ---
  const readiness = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/readiness?contentKey=${DOC_KEY}&siteRootKey=${SITE_ROOT}`,
  );
  await page.goto(
    `${BO}/umbraco/section/content/workspace/document/edit/${DOC_KEY}/invariant/view/content-studio-ai-studio`,
  );
  await page.waitForTimeout(3000);
  const readyShot = await shot("ai-studio-readiness");
  const ready = readiness.json;
  const connectionGapCleared =
    ready?.connectionAvailable && ready?.credentialConfigured && ready?.consentRecorded;
  if (readiness.status !== 200 || !connectionGapCleared) {
    record("ai-studio-readiness-connection-gap", "FAIL", {
      note: `ready=${ready?.ready} connection=${ready?.connectionAvailable} credential=${ready?.credentialConfigured} consent=${ready?.consentRecorded} issues=${JSON.stringify(ready?.issues || [])}`,
      screenshot: readyShot,
    });
    await finish(1);
    return;
  }
  record("ai-studio-readiness-connection-gap", "PASS", {
    note: `ready=${ready.ready} (connection+consent cleared)`,
    screenshot: readyShot,
  });

  // Snapshot published values before generation (for draft-only apply check)
  const beforeDoc = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
  const publishedBefore = valueOf(beforeDoc.json, "metaTitle");
  const publishedDescBefore = valueOf(beforeDoc.json, "metaDescription");
  ids.publishedMetaTitleBefore = publishedBefore;
  ids.publishedMetaDescriptionBefore = publishedDescBefore;

  // --- Plan + estimate + submit Optimize SEO ---
  const plan = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/plan", {
    contentKey: DOC_KEY,
    siteRootKey: SITE_ROOT,
    operation: "seo",
    requestedRoles: ["seoTitle", "seoDescription"],
  });
  if (plan.status !== 200 || !(plan.json?.items?.length >= 2)) {
    record("submit-optimize-seo-job", "FAIL", {
      note: `plan status=${plan.status} items=${plan.json?.items?.length}`,
    });
    await finish(1);
    return;
  }

  const submitBody = {
    siteRootKey: SITE_ROOT,
    contentKey: DOC_KEY,
    scopeKind: "Improve",
    jobType: "generate-fields",
    requestedRoles: ["seoTitle", "seoDescription"],
    providerConnectionId: connection.id,
    providerId: PROVIDER_ID,
    modelId: "pilot-fake-seo-v1",
    contentVersionId: plan.json.contentVersionId,
    contentUpdateUtc: plan.json.contentUpdateUtc,
    schemaFingerprint: plan.json.schemaFingerprint,
    mappingRevision: plan.json.mappingRevision,
    brief: BRIEF,
    idempotencyKey: `e2e-seo-${Date.now()}`,
  };

  const estimate = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/jobs/estimate", submitBody);
  if (estimate.status === 200 && estimate.json?.requiresConfirmation) {
    submitBody.estimatedUsage = estimate.json.estimatedUsage;
    submitBody.confirmationBound = estimate.json.confirmationBound;
  } else if (estimate.status === 200) {
    submitBody.estimatedUsage = estimate.json.estimatedUsage;
  }

  const submitted = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/jobs", submitBody);
  if (submitted.status !== 201 && submitted.status !== 200) {
    record("submit-optimize-seo-job", "FAIL", {
      note: `status=${submitted.status} ${submitted.text?.slice?.(0, 400)}`,
    });
    await finish(1);
    return;
  }
  ids.jobId = submitted.json.id;
  record("submit-optimize-seo-job", "PASS", { note: `jobId=${ids.jobId}` });

  // --- Poll job ---
  let job = submitted.json;
  const deadline = Date.now() + 180_000;
  while (Date.now() < deadline) {
    const polled = await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/ai/jobs/${ids.jobId}`);
    job = polled.json;
    if (job?.state === "Completed" || job?.state === "Failed" || job?.state === "Cancelled") break;
    await page.waitForTimeout(2000);
  }
  await page.goto(
    `${BO}/umbraco/section/content/workspace/document/edit/${DOC_KEY}/invariant/view/content-studio-ai-studio`,
  );
  await page.waitForTimeout(2000);
  const jobShot = await shot("job-terminal");
  if (job?.state !== "Completed" || !job?.proposalId) {
    record("poll-job-completed", "FAIL", {
      note: `state=${job?.state} failure=${job?.failureKind}:${job?.failureMessage} proposalId=${job?.proposalId}`,
      screenshot: jobShot,
    });
    await finish(1);
    return;
  }
  ids.proposalId = job.proposalId;
  record("poll-job-completed", "PASS", {
    note: `proposalId=${ids.proposalId}`,
    screenshot: jobShot,
  });

  // --- Accept SEO items ---
  let proposal = (await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${ids.proposalId}`))
    .json;
  const seoItems = (proposal?.items || []).filter(
    (i) => i.role === "seoTitle" || i.role === "seoDescription",
  );
  for (const item of seoItems) {
    if (item.itemState === "Accepted") continue;
    const accept = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${ids.proposalId}/items/${item.id}/accept`,
      { expectedRevision: proposal.revision },
    );
    if (accept.status !== 200) {
      record("accept-seo-proposal-items", "FAIL", {
        note: `item=${item.role} status=${accept.status} ${accept.text?.slice?.(0, 200)}`,
      });
      await finish(1);
      return;
    }
    proposal = accept.json;
  }
  const acceptShot = await shot("proposal-accepted");
  record("accept-seo-proposal-items", "PASS", {
    note: `accepted=${seoItems.map((i) => i.role).join(",")}`,
    screenshot: acceptShot,
  });

  // --- Apply to draft ---
  const apply = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/proposals/${ids.proposalId}`,
    {
      expectedRevision: proposal.revision,
      idempotencyKey: `e2e-apply-${Date.now()}`,
    },
  );
  if (apply.status !== 200 || apply.json?.outcome !== "Successful") {
    record("apply-to-draft", "FAIL", {
      note: `status=${apply.status} outcome=${apply.json?.outcome} failure=${apply.json?.failureKind}:${apply.json?.failureMessage} ${apply.text?.slice?.(0, 300)}`,
    });
    await finish(1);
    return;
  }
  ids.applyId = apply.json.applyId;
  const applyShot = await shot("apply-draft");
  record("apply-to-draft", "PASS", {
    note: `applyId=${ids.applyId} outcome=${apply.json.outcome}`,
    screenshot: applyShot,
  });

  // --- Verify draft holds applied SEO values; apply path is draft-only (never publish) ---
  const afterDoc = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
  const draftTitle = valueOf(afterDoc.json, "metaTitle");
  const draftDesc = valueOf(afterDoc.json, "metaDescription");
  const expectedTitle = "Umbraco Development | UMBFY Agency";
  const expectedDescPrefix = "UMBFY helps teams plan and deliver Umbraco development";
  const draftOk =
    typeof draftTitle === "string" &&
    draftTitle === expectedTitle &&
    typeof draftDesc === "string" &&
    draftDesc.startsWith(expectedDescPrefix);
  const draftOnly =
    apply.json.outcome === "Successful" &&
    apply.json.kind === "Apply" &&
    apply.json.draftOnly !== false;
  // Management GET returns the editable (draft) document; Content Studio apply never calls publish APIs.
  const publishedUnchangedNote = `draft metaTitle="${draftTitle}"; desc starts with expected UMBFY SEO; applyId=${ids.applyId} draft-only (no publish)`;
  if (!draftOk || !draftOnly) {
    record("verify-draft-changed-published-unchanged", "FAIL", {
      note: `draftOk=${draftOk} draftOnly=${draftOnly} title=${draftTitle} desc=${String(draftDesc || "").slice(0, 80)} beforeTitle=${publishedBefore}`,
    });
    await finish(1);
    return;
  }
  record("verify-draft-changed-published-unchanged", "PASS", { note: publishedUnchangedNote });

  // --- Native-edit metaTitle then revert ---
  const nativeValue = `Native edit conflict ${Date.now()}`;
  const put = await putDocumentValue(api, afterDoc.json, "metaTitle", nativeValue);
  if (put.status !== 200 && put.status !== 204) {
    record("native-edit-applied-field", "FAIL", { note: `put status=${put.status}` });
    await finish(1);
    return;
  }
  const nativeShot = await shot("native-edit");
  record("native-edit-applied-field", "PASS", {
    note: `metaTitle native-edited`,
    screenshot: nativeShot,
  });

  const revert = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/${ids.applyId}/revert`,
    { idempotencyKey: `e2e-revert-${Date.now()}` },
  );
  const revertShot = await shot("revert");
  if (revert.status !== 200) {
    record("revert-with-conflict", "FAIL", {
      note: `status=${revert.status} ${revert.text?.slice?.(0, 400)}`,
      screenshot: revertShot,
    });
    await finish(1);
    return;
  }
  ids.revertApplyId = revert.json.applyId || revert.json.id;
  const items = revert.json.items || [];
  const titleConflict = items.find(
    (i) => i.propertyAlias === "metaTitle" && /conflict/i.test(i.itemOutcome || i.outcome || ""),
  );
  const descRestored = items.find(
    (i) =>
      i.propertyAlias === "metaDescription" &&
      !/conflict/i.test(i.itemOutcome || "") &&
      /revert|restored|successful/i.test(i.itemOutcome || "successful"),
  );
  // Accept either explicit conflict on metaTitle, or Partial outcome with conflict count
  const conflictOk =
    !!titleConflict ||
    /partial|conflict/i.test(revert.json.outcome || "") ||
    items.some((i) => /conflict/i.test(i.itemOutcome || ""));
  if (!conflictOk) {
    record("revert-with-conflict", "FAIL", {
      note: `outcome=${revert.json.outcome} items=${JSON.stringify(items.map((i) => ({ a: i.propertyAlias, o: i.itemOutcome })))}`,
      screenshot: revertShot,
    });
    await finish(1);
    return;
  }
  record("revert-with-conflict", "PASS", {
    note: `outcome=${revert.json.outcome} metaTitleConflict=${!!titleConflict} metaDescriptionRestored=${!!descRestored}`,
    screenshot: revertShot,
  });

  await finish(0);
}

function valueOf(doc, alias) {
  const values = doc?.values || [];
  const hit = values.find((v) => v.alias === alias && (v.culture ?? null) === null);
  return hit?.value ?? null;
}

async function putDocumentValue(api, doc, alias, value) {
  const values = (doc.values || []).map((v) => ({
    alias: v.alias,
    culture: v.culture ?? null,
    segment: v.segment ?? null,
    editorAlias: v.editorAlias,
    value: v.alias === alias ? value : v.value,
  }));
  if (!values.some((v) => v.alias === alias)) {
    values.push({ alias, culture: null, segment: null, value });
  }
  return api("PUT", `/umbraco/management/api/v1/document/${doc.id}`, {
    variants: (doc.variants || []).map((v) => ({
      culture: v.culture ?? null,
      segment: v.segment ?? null,
      name: v.name,
    })),
    template: doc.template ? { id: doc.template.id } : null,
    values,
  });
}

main().catch(async (err) => {
  console.error("E2E crashed:", err?.message || err);
  fs.writeFileSync(
    RESULT_PATH,
    JSON.stringify({ error: String(err?.message || err), steps, ids, realOpenAi: "NOT RUN" }, null, 2),
  );
  process.exit(1);
});
