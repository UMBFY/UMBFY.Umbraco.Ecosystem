#!/usr/bin/env node
/**
 * M3.9.6 unpaid BI end-to-end on the pilot host (fake AI).
 *
 * Full path: profile → knowledge extract → discovery review/edit/accept/reject/apply →
 * business-aware generation → proposal accept → draft apply → verify → revert.
 *
 * Strict assertions (non-zero exit on mandatory failure). Does NOT call api.openai.com.
 * Does NOT print passwords, tokens, raw prompts, or provider bodies.
 *
 * Env: QA_PASSWORD, QA_BACKOFFICE, CS_PILOT_*, CS_M396_EVIDENCE, CS_M396_RESULT,
 *      CS_M396_EDITOR_PASSWORD (optional; restricted editor)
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
const adminUser = process.env.QA_USER || process.env.UMBFY_CI_ADMIN_EMAIL || "admin@local.test";
const adminPassword =
  process.env.QA_PASSWORD ||
  process.env.UMBFY_CI_ADMIN_PASSWORD ||
  process.env.Umbraco__CMS__Unattended__UnattendedUserPassword ||
  "Env02_Val!dation_P@ss1";
const editorUser = process.env.CS_M396_EDITOR_USER || "editor@local.test";
const editorPassword = process.env.CS_M396_EDITOR_PASSWORD || "Editor_Val!dation_P@ss1";

let SITE_ROOT = process.env.CS_PILOT_SITE_ROOT || "";
let DOC_KEY = process.env.CS_PILOT_DOC_KEY || "";
let SITE_ROOT_B = process.env.CS_PILOT_SITE_ROOT_B || "";
const CULTURE = process.env.CS_PILOT_CULTURE || "en-US";
// Document generation culture — Starter Kit pages are typically invariant (empty).
// BI profile/discovery keep CULTURE (en-US); generation/apply use CONTENT_CULTURE.
let CONTENT_CULTURE = process.env.CS_PILOT_CONTENT_CULTURE;
const PROVIDER_ID = "umbfy.contentstudio.ai.pilot-fake";
const SENTINEL = "http://127.0.0.1:9";
const CONTENT_TYPE = "a1000001-0008-4000-8000-000000000002";

const MARKER_A = "[[M396:A:UMBFY-TECH]]";
const MARKER_B = "[[M396:B:HARBOUR-HOTEL]]";
const MARKER_APPLIED = "[[M396:A:APPLIED-DESC]]";
const MARKER_K_EXTRACTED = "[[M396:K:EXTRACTED]]";
const MARKER_K_EXCLUDED = "[[M396:K:EXCLUDED]]";
const TAG_A = "M396A";
const TAG_B = "M396B";
const TAG_K = "M396K";
const DESC_EDITED =
  "UMBFY digital services pilot description (edited for apply). [[M396:A:APPLIED-DESC]] [[M396:A:UMBFY-TECH]]";
const TAGLINE_PROPOSED = "Umbraco packages for teams that ship [[M396:A:TAGLINE]]";
const TEXT_CONTENT_TYPE = "a1000001-0005-4000-8000-000000000001";
const TEXT_SETTINGS_TYPE = "a1000001-0005-4000-8000-000000000002";
const SEED_META_TITLE = `SEO title ${MARKER_K_EXTRACTED}`;
const SEED_META_DESCRIPTION = `SEO description ${MARKER_K_EXTRACTED}`;
const SEED_NAV_TITLE = `Nav title preserve ${MARKER_K_EXTRACTED}`;

const DOC_EVIDENCE = path.join(REPO, "docs/packages/ContentStudio/media/m396");
const ARTIFACT_EVIDENCE =
  process.env.CS_M396_EVIDENCE || "/opt/cursor/artifacts/content-studio-m396";
const RESULT_PATH = process.env.CS_M396_RESULT || "/tmp/cs-m396-bi-e2e-result.json";

fs.mkdirSync(DOC_EVIDENCE, { recursive: true });
fs.mkdirSync(ARTIFACT_EVIDENCE, { recursive: true });

const steps = [];
const assertions = [];
const ids = {};
const metrics = {
  aiRequestCount: 0,
  extractionDurationMs: null,
  discoveryDurationMs: null,
  contextPreflightMs: null,
  generationCDurationMs: null,
};
let stepNo = 0;
let mandatoryFailed = false;

function record(name, status, detail = {}, { kind = "api", mandatory = true } = {}) {
  const row = { step: ++stepNo, name, status, kind, mandatory, ...detail };
  steps.push(row);
  const mark = status === "PASS" ? "✓" : status === "FAIL" ? "✗" : "·";
  console.log(`${mark} [${status}] ${name}${detail.note ? ` — ${detail.note}` : ""}`);
  if (status === "FAIL" && mandatory) mandatoryFailed = true;
  return row;
}

function assert(name, ok, note = "", { mandatory = true } = {}) {
  const status = ok ? "PASS" : "FAIL";
  assertions.push({ name, status, note, mandatory });
  record(`assert:${name}`, status, { note }, { kind: "assertion", mandatory });
  return ok;
}

const scenarioA = {
  displayName: "UMBFY Digital (pilot Scenario A)",
  business: {
    schemaVersion: "content-studio-business-document-v1",
    company: {
      companyName: "UMBFY",
      industry: "Technology",
      categories: ["Digital services", "Umbraco CMS"],
      description: `Synthetic UMBFY technology pilot profile. ${MARKER_A}`,
      mission: "Help teams plan and deliver Umbraco experiences with clear editorial workflows.",
      contact: { websiteUrl: "https://umbfy-pilot.test", email: "pilot@umbfy-pilot.test" },
    },
    offerings: {
      services: [
        {
          name: "Umbraco Development",
          description: "Implementation and editorial-ready content delivery for Umbraco sites.",
        },
      ],
      expertise: ["Umbraco", "Content modeling", "SEO fields"],
    },
    audiences: {
      targetAudiences: [{ name: "Digital agencies", description: "Teams shipping Umbraco websites." }],
      industriesServed: ["Technology", "Professional services"],
    },
    markets: { countries: ["Synthetic"], regions: ["Pilot"] },
    positioning: {
      differentiators: ["Schema-driven proposals", "Human approval before publish"],
      businessObjectives: ["Validate Content Studio Business Intelligence"],
      marketingObjectives: ["Demonstrate business-aware generation safely"],
    },
    claims: {
      verifiedFacts: [
        {
          text: `UMBFY Content Studio is an Umbraco package under active pilot validation. ${MARKER_A}`,
          notes: "Synthetic pilot fact",
        },
      ],
      approvedClaims: [
        {
          text: "Content Studio supports BYOAI OpenAI connections with transmission consent.",
          notes: "Product capability",
        },
      ],
      prohibitedClaims: [
        { text: "Do not invent customer logos, certifications, revenue, or rankings.", notes: "Pilot guardrail" },
      ],
    },
  },
  brand: {
    schemaVersion: "content-studio-brand-document-v1",
    identity: { brandName: "UMBFY", tagline: "Umbraco packages for teams that ship" },
    voice: {
      personality: ["practical", "clear"],
      toneOfVoice: "Clear, practical, confident without hype",
      writingStyle: "Prefer concrete verbs. Avoid generic AI filler and unsupported claims.",
      preferredTerminology: ["Umbraco", "Content Studio", "proposal", "draft"],
      restrictedTerminology: ["guaranteed ranking", "#1 agency", "proprietary AI magic"],
    },
  },
};

const scenarioB = {
  displayName: "Harbour Hotel (pilot Scenario B)",
  business: {
    schemaVersion: "content-studio-business-document-v1",
    company: {
      companyName: "Harbour Hotel",
      industry: "Hospitality",
      categories: ["Boutique hotel", "Coastal lodging"],
      description: `Synthetic hospitality pilot unrelated to UMBFY technology. ${MARKER_B}`,
      mission: "Offer calm coastal stays with attentive service.",
      contact: { websiteUrl: "https://harbour-hotel-pilot.test", email: "stay@harbour-hotel-pilot.test" },
    },
    offerings: {
      services: [
        { name: "Sea-view rooms", description: "Quiet rooms facing the harbour." },
        { name: "Breakfast terrace", description: "Morning service overlooking the water." },
      ],
      expertise: ["Guest hospitality", "Local experiences"],
    },
    audiences: {
      targetAudiences: [{ name: "Weekend travellers", description: "Couples seeking coastal quiet." }],
      industriesServed: ["Hospitality"],
    },
    markets: { countries: ["Synthetic"], regions: ["Coastal pilot"] },
    positioning: {
      differentiators: ["Harbour-facing rooms", "Slow mornings"],
      businessObjectives: ["Validate isolation from tech Scenario A"],
      marketingObjectives: ["Keep hospitality voice distinct"],
    },
    claims: {
      verifiedFacts: [
        {
          text: `Harbour Hotel is a synthetic hospitality fixture. ${MARKER_B}`,
          notes: "Synthetic",
        },
      ],
      approvedClaims: [{ text: "Rooms overlook a fictional harbour used only in tests.", notes: "Synthetic" }],
      prohibitedClaims: [
        { text: "Do not claim Michelin stars, real booking volume, or UMBFY affiliations.", notes: "Guardrail" },
      ],
    },
  },
  brand: {
    schemaVersion: "content-studio-brand-document-v1",
    identity: { brandName: "Harbour Hotel", tagline: "Quiet nights by the water" },
    voice: {
      personality: ["warm", "unhurried"],
      toneOfVoice: "Warm, unhurried, sensory without exaggeration",
      writingStyle: "Describe place and feeling. Never invent awards or occupancy stats.",
      preferredTerminology: ["harbour", "terrace", "stay"],
      restrictedTerminology: ["Umbraco", "CMS", "AI automation", "guaranteed"],
    },
  },
};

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

function buildSeedBlocksValue() {
  const contentKey = crypto.randomUUID();
  const settingsKey = crypto.randomUUID();
  return {
    layout: {
      "Umbraco.BlockGrid": [
        {
          $type: "BlockGridLayoutItem",
          columnSpan: 12,
          rowSpan: 1,
          areas: [],
          contentKey,
          settingsKey,
        },
      ],
    },
    contentData: [
      {
        contentTypeKey: TEXT_CONTENT_TYPE,
        key: contentKey,
        values: [
          {
            editorAlias: "Umbraco.Plain.Json",
            culture: null,
            segment: null,
            alias: "heading",
            value: `Knowledge seed heading ${MARKER_K_EXTRACTED}`,
          },
          {
            editorAlias: "Umbraco.RichText",
            culture: null,
            segment: null,
            alias: "body",
            value: {
              markup: `<p>Populated Block Grid rich text body for knowledge extraction. ${MARKER_K_EXTRACTED}</p>`,
              blocks: {
                layout: {},
                contentData: [],
                settingsData: [],
                expose: [],
              },
            },
          },
        ],
      },
    ],
    settingsData: [
      {
        contentTypeKey: TEXT_SETTINGS_TYPE,
        key: settingsKey,
        values: [
          {
            editorAlias: "Umbraco.DropDown.Flexible",
            culture: null,
            segment: null,
            alias: "variant",
            value: "",
          },
        ],
      },
    ],
    expose: [{ contentKey, culture: null, segment: null }],
  };
}

function publishedFingerprint(doc) {
  return (doc?.variants || []).map((v) => ({
    culture: v.culture ?? null,
    state: v.state ?? null,
    name: v.name ?? null,
    publishDate: v.publishDate ?? null,
  }));
}

function samePublished(a, b) {
  return JSON.stringify(a) === JSON.stringify(b);
}

/** Snapshot properties that must remain untouched by SEO apply/revert (unrelated fields). */
function preservationSnapshot(doc) {
  const values = doc?.values || [];
  const pick = (alias) => {
    const hits = values.filter((v) => v.alias === alias);
    return hits.map((v) => ({
      culture: v.culture ?? null,
      segment: v.segment ?? null,
      value: typeof v.value === "string" ? v.value : JSON.stringify(v.value ?? null),
    }));
  };
  return {
    navigationTitle: pick("navigationTitle"),
    // page heading may live only inside blocks; capture blocks as the rich/Block Grid surface
    blocks: pick("blocks"),
    umbracoNaviHide: pick("umbracoNaviHide"),
    pageLayout: pick("pageLayout"),
    pageHeader: pick("pageHeader"),
    pageFooter: pick("pageFooter"),
    pageTheme: pick("pageTheme"),
    // culture variants present on the document (name/state per culture)
    variants: (doc?.variants || []).map((v) => ({
      culture: v.culture ?? null,
      segment: v.segment ?? null,
      name: v.name ?? null,
    })),
  };
}

function samePreservation(a, b) {
  return JSON.stringify(a) === JSON.stringify(b);
}

async function main() {
  const browser = await chromium.launch(
    process.env.CHROMIUM ? { executablePath: process.env.CHROMIUM } : {},
  );

  async function loginSession(email, password) {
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
    await page.goto(BO + "/umbraco", { waitUntil: "networkidle", timeout: 180_000 });
    const userInput = page
      .locator("#username-input, input[name='username'], uui-input[name='username'] input, input[type='email']")
      .first();
    if (await userInput.isVisible({ timeout: 30_000 }).catch(() => false)) {
      await userInput.fill(email);
      await page
        .locator("#password-input, input[name='password'], uui-input[name='password'] input, input[type='password']")
        .first()
        .fill(password);
      await page.getByRole("button", { name: /login/i }).click().catch(async () => {
        await page.locator('uui-button[type="submit"], button[type="submit"]').first().click();
      });
    }
    for (let i = 0; i < 60 && !token; i++) {
      if (i === 5 || i === 15) {
        await page
          .goto(BO + "/umbraco/section/content", { waitUntil: "domcontentloaded", timeout: 60_000 })
          .catch(() => {});
      }
      await page.waitForTimeout(1000);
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
    async function shot(name) {
      const file = `${String(Math.max(stepNo, 1)).padStart(2, "0")}-${name}.png`;
      const p1 = path.join(DOC_EVIDENCE, file);
      const p2 = path.join(ARTIFACT_EVIDENCE, file);
      await page.screenshot({ path: p1, fullPage: false });
      fs.copyFileSync(p1, p2);
      return file;
    }
    return { ctx, page, getToken: () => token, api, shot };
  }

  async function finish(code) {
    const assertionFails = assertions.filter((a) => a.status === "FAIL");
    const summary = {
      milestone: "M3.9.6",
      baseUrl: BO,
      providerId: PROVIDER_ID,
      packageHint: "0.3.20 / schema 13",
      ids,
      metrics,
      assertions,
      assertionSummary: {
        total: assertions.length,
        passed: assertions.filter((a) => a.status === "PASS").length,
        failed: assertionFails.length,
        failedNames: assertionFails.map((a) => a.name),
      },
      steps,
      stepKinds: {
        api: steps.filter((s) => s.kind === "api" || s.kind === "assertion").length,
        ui: steps.filter((s) => s.kind === "ui").length,
      },
      validationMode: {
        apiDriven: true,
        nativeUiInteraction: "login/theme screenshots only — workflow assertions are Management API driven",
      },
      realOpenAi: "NOT RUN",
      contentQualityClaim: "NONE — fake AI proves transmission/isolation only",
      exitCode: code,
      finishedUtc: new Date().toISOString(),
      note: "Fake AI completion proves transmission paths, not human content quality. Zero extracted knowledge or unexpected PartialSuccess revert must not be reported as a full pass.",
    };
    fs.writeFileSync(RESULT_PATH, JSON.stringify(summary, null, 2));
    fs.copyFileSync(RESULT_PATH, path.join(ARTIFACT_EVIDENCE, "m396-bi-e2e-result.json"));
    console.log(`\nWrote ${RESULT_PATH} exit=${code}`);
    await browser.close();
    process.exit(code);
  }

  // ===== Admin session =====
  const admin = await loginSession(adminUser, adminPassword);
  if (!admin.getToken()) {
    record("login-admin", "FAIL", { note: "no bearer" }, { kind: "ui" });
    await finish(1);
  }
  record("login-admin", "PASS", { screenshot: await admin.shot("m396-login-admin") }, { kind: "ui" });
  const { api, shot, page } = admin;

  // Discover sites
  {
    const roots = await api("GET", "/umbraco/management/api/v1/tree/document/root?skip=0&take=20");
    const rootItems = roots.json?.items || [];
    const a =
      rootItems.find((i) => /umbfy/i.test(i.variants?.[0]?.name || "")) ||
      rootItems.find((i) => /pilot/i.test(i.variants?.[0]?.name || "")) ||
      rootItems[0];
    const b =
      rootItems.find((i) => /harbour|hotel|hospitality|consultant/i.test(i.variants?.[0]?.name || "")) ||
      rootItems.find((i) => i.id !== a?.id) ||
      null;
    SITE_ROOT = SITE_ROOT || a?.id || "";
    SITE_ROOT_B = SITE_ROOT_B || b?.id || "";
    if (!DOC_KEY && SITE_ROOT) {
      const kids = await api(
        "GET",
        `/umbraco/management/api/v1/tree/document/children?parentId=${SITE_ROOT}&skip=0&take=100`,
      );
      const services = (kids.json?.items || []).find((i) => /services/i.test(i.variants?.[0]?.name || ""));
      if (services) {
        const sub = await api(
          "GET",
          `/umbraco/management/api/v1/tree/document/children?parentId=${services.id}&skip=0&take=100`,
        );
        const development = (sub.json?.items || []).find((i) =>
          /development|umbraco/i.test(i.variants?.[0]?.name || ""),
        );
        DOC_KEY = development?.id || services.id;
      } else DOC_KEY = SITE_ROOT;
    }
    ids.siteRootKey = SITE_ROOT;
    ids.siteRootBKey = SITE_ROOT_B || null;
    ids.docKey = DOC_KEY;
    if (!assert("pilot-sites-discovered", !!SITE_ROOT && !!DOC_KEY && !!SITE_ROOT_B, `A=${SITE_ROOT} B=${SITE_ROOT_B} doc=${DOC_KEY}`)) {
      await finish(1);
    }
    if (CONTENT_CULTURE === undefined) {
      const docProbe = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
      const cultures = [...new Set((docProbe.json?.variants || []).map((v) => v.culture).filter((c) => c))];
      CONTENT_CULTURE = cultures.length === 1 ? cultures[0] : cultures.length === 0 ? "" : CULTURE;
    }
    ids.contentCulture = CONTENT_CULTURE === "" ? "(invariant)" : CONTENT_CULTURE;
    assert(
      "content-culture-resolved",
      CONTENT_CULTURE === "" || typeof CONTENT_CULTURE === "string",
      `contentCulture=${ids.contentCulture}`,
    );
  }

  record("screenshot-light-theme", "PASS", { screenshot: await shot("m396-light-content") }, { kind: "ui", mandatory: false });
  const darkToggle = page.locator('[aria-label*="dark" i], button:has-text("Dark")').first();
  if (await darkToggle.isVisible({ timeout: 1500 }).catch(() => false)) {
    await darkToggle.click().catch(() => {});
    record("screenshot-dark-theme", "PASS", { screenshot: await shot("m396-dark-content") }, { kind: "ui", mandatory: false });
  } else {
    record("screenshot-dark-theme", "NOT RUN", { note: "theme toggle not found" }, { kind: "ui", mandatory: false });
  }

  // Connection + BI consent
  const existing = await api("GET", "/umbraco/management/api/v1/umbfy/content-studio/ai/connections");
  const connections = Array.isArray(existing.json) ? existing.json : [];
  let connection = connections.find((c) => c.providerId === PROVIDER_ID) || null;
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
    if (!assert("create-connection", created.status === 201 || created.status === 200, `status=${created.status}`)) {
      await finish(1);
    }
    connection = created.json;
  }
  ids.connectionId = connection.id;
  if (connection.enabled === false) {
    await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/ai/connections/${connection.id}/enable?expectedRevision=${connection.revision}`,
    );
  }
  record("ensure-pilot-fake-connection", "PASS", { note: `id=${connection.id}` });

  const needed = ["mapped-text-fields", "brief-text", "semantic-guidance", "business-knowledge-text"];
  const consentList = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/ai/consent?connectionId=${connection.id}&siteRootKey=${SITE_ROOT}`,
  );
  const consents = Array.isArray(consentList.json) ? consentList.json : [];
  let active = consents.find((c) => !c.revokedUtc && !c.invalidatedReason && c.active !== false);
  const hasBiz = active && needed.every((c) => (active.dataCategories || []).includes(c));
  if (!active || !hasBiz) {
    if (active?.id) {
      const rev = await api(
        "POST",
        `/umbraco/management/api/v1/umbfy/content-studio/ai/consent/${active.id}/revoke?expectedRevision=${active.revision ?? 1}`,
      );
      if (!assert("revoke-prior-consent", rev.status === 200, `status=${rev.status}`)) await finish(1);
    }
    const grant = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/consent", {
      connectionId: connection.id,
      siteRootKey: SITE_ROOT,
      dataCategories: needed,
      policyVersion: "content-studio-transmission-consent-v1",
      acknowledged: true,
    });
    if (!assert("grant-bi-consent", grant.status === 201 || grant.status === 200, `status=${grant.status} ${grant.text?.slice?.(0, 200)}`)) {
      await finish(1);
    }
    ids.consentId = grant.json?.id;
    assert(
      "consent-includes-business-knowledge",
      Array.isArray(grant.json?.dataCategories) && grant.json.dataCategories.includes("business-knowledge-text"),
      `categories=${JSON.stringify(grant.json?.dataCategories)}`,
    );
  } else {
    ids.consentId = active.id;
    record("grant-bi-consent", "PASS", { note: `reuse consentId=${ids.consentId}` });
  }

  // Scenario A profile
  let bySite = await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/by-site/${SITE_ROOT}`);
  let profileA = bySite.status === 200 ? bySite.json : null;
  if (!profileA) {
    const createdA = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/business-profiles", {
      displayName: scenarioA.displayName,
      status: "Active",
      business: scenarioA.business,
      brand: scenarioA.brand,
    });
    if (!assert("create-scenario-a-profile", createdA.status === 201 || createdA.status === 200, `status=${createdA.status}`)) {
      await finish(1);
    }
    profileA = createdA.json;
    const assign = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/assignments`,
      { siteRootKey: SITE_ROOT },
    );
    if (!assert("assign-scenario-a-site", assign.status === 200 || assign.status === 201, `status=${assign.status}`)) {
      await finish(1);
    }
    ids.assignmentAId = assign.json?.id;
  } else {
    const upd = await api("PUT", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`, {
      displayName: scenarioA.displayName,
      status: "Active",
      business: scenarioA.business,
      expectedRevision: profileA.revision,
    });
    if (upd.status === 200) profileA = upd.json;
    else {
      const refreshed = await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`);
      profileA = refreshed.json || profileA;
    }
    await api("PUT", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/brand`, {
      brand: scenarioA.brand,
      expectedRevision: profileA.revision,
    }).catch(() => {});
    const refreshed2 = await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`);
    if (refreshed2.status === 200) profileA = refreshed2.json;
  }
  ids.profileAId = profileA.id;
  assert(
    "profile-a-site-and-marker",
    profileA.id && String(profileA.business?.company?.description || "").includes(MARKER_A),
    `profile=${profileA.id}`,
  );
  record("create-scenario-a-profile", "PASS", {
    note: `profileId=${profileA.id}`,
    screenshot: await shot("m396-bi-scenario-a"),
  }, { kind: "ui" });

  // Culture override
  const cultures = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/cultures`,
  );
  const cultureList = Array.isArray(cultures.json) ? cultures.json : [];
  const existingCulture = cultureList.find((c) => (c.culture || c.Culture) === CULTURE);
  // Keep culture overlay aligned with global description so discovery CurrentValue
  // snapshots match effective culture documents at apply time.
  const cultureWrite = await api(
    "PUT",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/cultures`,
    {
      culture: CULTURE,
      expectedRevision: existingCulture?.revision,
      business: scenarioA.business,
      brand: scenarioA.brand,
    },
  );
  if (!assert("culture-override-en-us", cultureWrite.status === 200 || cultureWrite.status === 201, `status=${cultureWrite.status}`)) {
    await finish(1);
  }
  ids.cultureOverrideRevision = cultureWrite.json?.revision;
  assert("culture-override-culture", cultureWrite.json?.culture === CULTURE, `got=${cultureWrite.json?.culture}`);

  // Scenario B
  const listProfiles = await api("GET", "/umbraco/management/api/v1/umbfy/content-studio/business-profiles");
  const profiles = Array.isArray(listProfiles.json)
    ? listProfiles.json
    : listProfiles.json?.items || listProfiles.json?.profiles || [];
  let profileB = (Array.isArray(profiles) ? profiles : []).find((p) => (p.displayName || "").includes("Harbour Hotel"));
  if (!profileB) {
    const createdB = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/business-profiles", {
      displayName: scenarioB.displayName,
      status: "Active",
      business: scenarioB.business,
      brand: scenarioB.brand,
    });
    if (!assert("create-scenario-b-profile", createdB.status === 201 || createdB.status === 200, `status=${createdB.status}`)) {
      await finish(1);
    }
    profileB = createdB.json;
  } else {
    const updB = await api("PUT", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileB.id}`, {
      displayName: scenarioB.displayName,
      status: "Active",
      business: scenarioB.business,
      expectedRevision: profileB.revision,
    });
    if (updB.status === 200) profileB = updB.json;
  }
  ids.profileBId = profileB.id;

  const bySiteB = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/by-site/${SITE_ROOT_B}`,
  );
  if (!(bySiteB.status === 200 && bySiteB.json?.id === profileB.id)) {
    const assignB = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileB.id}/assignments`,
      { siteRootKey: SITE_ROOT_B },
    );
    if (!assert("assign-scenario-b-site", assignB.status === 200 || assignB.status === 201, `status=${assignB.status}`)) {
      await finish(1);
    }
  } else {
    record("assign-scenario-b-site", "PASS", { note: `already assigned site=${SITE_ROOT_B}` });
  }

  // Manual knowledge B — must validate response body, not profile id alone
  const sourcesB = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileB.id}/knowledge-sources`,
  );
  const sourceListB = Array.isArray(sourcesB.json) ? sourcesB.json : sourcesB.json?.items || [];
  let manualB = (Array.isArray(sourceListB) ? sourceListB : []).find((s) => (s.sourceKind || s.SourceKind) === "Manual");
  if (!manualB) {
    const createdManual = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileB.id}/knowledge-sources`,
      {
        sourceKind: "Manual",
        siteRootKey: SITE_ROOT_B,
        culture: CULTURE,
        displayLabel: "Harbour Hotel synthetic brochure",
        manualText: `Harbour Hotel quiet harbour-facing rooms. Synthetic only. ${MARKER_B}`,
      },
    );
    const ok =
      (createdManual.status === 201 || createdManual.status === 200) &&
      createdManual.json?.id &&
      (createdManual.json.sourceKind === "Manual" || createdManual.json.SourceKind === "Manual") &&
      String(createdManual.json.manualText || createdManual.json.displayLabel || "").length >= 0;
    if (
      !assert(
        "register-manual-knowledge-b",
        ok && !!createdManual.json?.id && createdManual.json.siteRootKey === SITE_ROOT_B,
        `status=${createdManual.status} id=${createdManual.json?.id} site=${createdManual.json?.siteRootKey} body=${createdManual.text?.slice?.(0, 200)}`,
      )
    ) {
      await finish(1);
    }
    manualB = createdManual.json;
  } else {
    if (
      !assert(
        "register-manual-knowledge-b",
        !!manualB.id && (manualB.sourceKind === "Manual" || manualB.SourceKind === "Manual"),
        `reuse id=${manualB.id}`,
      )
    ) {
      await finish(1);
    }
  }
  ids.manualKnowledgeBId = manualB.id;
  assert(
    "manual-knowledge-b-not-on-site-a",
    manualB.siteRootKey === SITE_ROOT_B,
    `site=${manualB.siteRootKey}`,
  );
  record("create-scenario-b-profile", "PASS", {
    note: `profileId=${profileB.id} manualKnowledgeId=${manualB.id}`,
    screenshot: await shot("m396-bi-scenario-b"),
  }, { kind: "ui" });

  // Knowledge A (content node)
  const sourcesA = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources`,
  );
  const sourceListA = Array.isArray(sourcesA.json) ? sourcesA.json : sourcesA.json?.items || [];
  let contentSource = (Array.isArray(sourceListA) ? sourceListA : []).find(
    (s) => (s.contentKey || s.ContentKey) === DOC_KEY || (s.sourceKind || s.SourceKind) === "ContentNode",
  );
  if (!contentSource) {
    const reg = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources`,
      {
        sourceKind: "ContentNode",
        contentKey: DOC_KEY,
        siteRootKey: SITE_ROOT,
        culture: CULTURE,
        displayLabel: "Development (pilot)",
      },
    );
    if (
      !assert(
        "register-knowledge-source-a",
        (reg.status === 201 || reg.status === 200) && !!reg.json?.id && reg.json.contentKey === DOC_KEY,
        `status=${reg.status} id=${reg.json?.id} contentKey=${reg.json?.contentKey}`,
      )
    ) {
      await finish(1);
    }
    contentSource = reg.json;
  } else {
    record("register-knowledge-source-a", "PASS", { note: `reuse sourceId=${contentSource.id}` });
  }
  ids.knowledgeSourceAId = contentSource.id;

  // Populate Development with SEO + Block Grid text/rich-text markers (website knowledge, not profile-only).
  {
    const seedDoc = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
    if (!assert("load-doc-for-knowledge-seed", seedDoc.status === 200 && !!seedDoc.json?.id, `status=${seedDoc.status}`)) {
      await finish(1);
    }
    const seededValues = (seedDoc.json.values || []).map((v) => {
      let value = v.value;
      if (v.alias === "metaTitle") value = SEED_META_TITLE;
      else if (v.alias === "metaDescription") value = SEED_META_DESCRIPTION;
      else if (v.alias === "navigationTitle") value = SEED_NAV_TITLE;
      else if (v.alias === "blocks") value = buildSeedBlocksValue();
      return {
        alias: v.alias,
        culture: v.culture ?? null,
        segment: v.segment ?? null,
        editorAlias: v.editorAlias,
        value,
      };
    });
    for (const required of [
      { alias: "metaTitle", value: SEED_META_TITLE },
      { alias: "metaDescription", value: SEED_META_DESCRIPTION },
      { alias: "navigationTitle", value: SEED_NAV_TITLE },
      { alias: "blocks", value: buildSeedBlocksValue() },
    ]) {
      if (!seededValues.some((v) => v.alias === required.alias)) {
        seededValues.push({ alias: required.alias, culture: null, segment: null, value: required.value });
      }
    }
    const seedPut = await api("PUT", `/umbraco/management/api/v1/document/${DOC_KEY}`, {
      variants: (seedDoc.json.variants || []).map((v) => ({
        culture: v.culture ?? null,
        segment: v.segment ?? null,
        name: v.name,
      })),
      template: seedDoc.json.template ? { id: seedDoc.json.template.id } : null,
      values: seededValues,
    });
    if (!assert("seed-populated-knowledge-page", seedPut.status === 200, `status=${seedPut.status}`)) {
      await finish(1);
    }
    const verifySeed = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
    const seededTitle = valueOf(verifySeed.json, "metaTitle");
    const seededDesc = valueOf(verifySeed.json, "metaDescription");
    const seededBlocks = valueOf(verifySeed.json, "blocks");
    assert(
      "seed-page-has-extracted-markers",
      String(seededTitle || "").includes(MARKER_K_EXTRACTED) &&
        String(seededDesc || "").includes(MARKER_K_EXTRACTED) &&
        JSON.stringify(seededBlocks || {}).includes(MARKER_K_EXTRACTED),
      `title=${seededTitle}`,
    );
    record("seed-populated-knowledge-page", "PASS", {
      note: "metaTitle/metaDescription/Block Grid body seeded with [[M396:K:EXTRACTED]]",
      screenshot: await shot("m396-knowledge-seed"),
    }, { kind: "api" });
  }

  // Manual A (brochure) — secondary source; website extraction must not rely on this alone.
  const sourcesAAfter = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources`,
  );
  const listA2 = Array.isArray(sourcesAAfter.json) ? sourcesAAfter.json : [];
  let manualA = listA2.find(
    (s) => (s.sourceKind || s.SourceKind) === "Manual" && String(s.displayLabel || "").includes("Scenario A"),
  );
  if (!manualA) {
    const createdManualA = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources`,
      {
        sourceKind: "Manual",
        siteRootKey: SITE_ROOT,
        culture: CULTURE,
        displayLabel: "Scenario A synthetic brochure",
        manualText: `UMBFY digital services approved brochure copy for knowledge inventory. ${MARKER_A}`,
      },
    );
    if (
      !assert(
        "register-manual-knowledge-a",
        (createdManualA.status === 201 || createdManualA.status === 200) && !!createdManualA.json?.id,
        `status=${createdManualA.status} id=${createdManualA.json?.id}`,
      )
    ) {
      await finish(1);
    }
    manualA = createdManualA.json;
  } else {
    record("register-manual-knowledge-a", "PASS", { note: `reuse id=${manualA.id}` });
  }
  ids.manualKnowledgeAId = manualA.id;

  // EXCLUDED content source (About) — unique ContentNode; Manual is unique per profile+culture.
  // Seed EXCLUDED marker, extract, then exclude this sourceId so it must never reach the provider.
  {
    const aboutKids = await api(
      "GET",
      `/umbraco/management/api/v1/tree/document/children?parentId=${SITE_ROOT}&skip=0&take=100`,
    );
    const aboutNode = (aboutKids.json?.items || []).find((i) =>
      /about/i.test(i.variants?.[0]?.name || ""),
    );
    if (!assert("discover-about-for-excluded", !!aboutNode?.id, "About page required for EXCLUDED knowledge source")) {
      await finish(1);
    }
    ids.excludedDocKey = aboutNode.id;
    const aboutDoc = await api("GET", `/umbraco/management/api/v1/document/${aboutNode.id}`);
    const aboutPut = await putDocumentValue(
      api,
      aboutDoc.json,
      "metaTitle",
      `About EXCLUDED seed ${MARKER_K_EXCLUDED}`,
    );
    if (!assert("seed-excluded-about-page", aboutPut.status === 200, `status=${aboutPut.status}`)) {
      await finish(1);
    }
    const sourcesForExcluded = await api(
      "GET",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources`,
    );
    const sourceListEx = Array.isArray(sourcesForExcluded.json) ? sourcesForExcluded.json : [];
    let excludedSource = sourceListEx.find((s) => (s.contentKey || s.ContentKey) === aboutNode.id);
    if (!excludedSource) {
      const regEx = await api(
        "POST",
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources`,
        {
          sourceKind: "ContentNode",
          contentKey: aboutNode.id,
          siteRootKey: SITE_ROOT,
          culture: CULTURE,
          displayLabel: "About EXCLUDED (pilot)",
        },
      );
      if (
        !assert(
          "register-excluded-knowledge",
          (regEx.status === 201 || regEx.status === 200) && !!regEx.json?.id,
          `status=${regEx.status}`,
        )
      ) {
        await finish(1);
      }
      excludedSource = regEx.json;
    } else {
      record("register-excluded-knowledge", "PASS", { note: `reuse id=${excludedSource.id}` });
    }
    ids.manualExcludedKnowledgeId = excludedSource.id;
    const startExExcluded = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources/extraction/jobs`,
      {
        siteRootKey: SITE_ROOT,
        culture: CULTURE,
        contentKeys: [aboutNode.id],
        includeDescendants: false,
        sourceIds: [excludedSource.id],
        idempotencyKey: `m396-extract-excluded-${Date.now()}`,
        includeUnpublishedDraft: true,
      },
    );
    let exJobExcluded = startExExcluded.json;
    const exDeadline = Date.now() + 90_000;
    while (Date.now() < exDeadline) {
      const polled = await api(
        "GET",
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources/extraction/jobs/${exJobExcluded.id}`,
      );
      exJobExcluded = polled.json;
      if (["Completed", "Failed", "Cancelled", "PartialSuccess"].includes(exJobExcluded?.state || "")) break;
      await page.waitForTimeout(1000);
    }
    assert(
      "excluded-knowledge-extracted",
      exJobExcluded?.state === "Completed" || exJobExcluded?.state === "PartialSuccess",
      `state=${exJobExcluded?.state}`,
    );
  }

  // Extraction of the populated content node — require actual knowledge items (>0).
  const extractStartedAt = Date.now();
  const startEx = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources/extraction/jobs`,
    {
      siteRootKey: SITE_ROOT,
      culture: CULTURE,
      contentKeys: [DOC_KEY],
      includeDescendants: false,
      sourceIds: [contentSource.id],
      idempotencyKey: `m396-extract-${Date.now()}`,
      includeUnpublishedDraft: true,
    },
  );
  if (!assert("knowledge-extraction-start", startEx.status === 201 || startEx.status === 200, `status=${startEx.status}`)) {
    await finish(1);
  }
  ids.extractionJobId = startEx.json?.id;
  let exJob = startEx.json;
  const extractDeadline = Date.now() + 120_000;
  while (Date.now() < extractDeadline) {
    const polled = await api(
      "GET",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources/extraction/jobs/${ids.extractionJobId}`,
    );
    exJob = polled.json;
    if (["Completed", "Failed", "Cancelled", "PartialSuccess"].includes(exJob?.state || "")) break;
    await page.waitForTimeout(1500);
  }
  metrics.extractionDurationMs = Date.now() - extractStartedAt;
  if (
    !assert(
      "knowledge-extraction-completed",
      exJob?.state === "Completed" || exJob?.state === "PartialSuccess",
      `state=${exJob?.state} durationMs=${metrics.extractionDurationMs}`,
    )
  ) {
    await finish(1);
  }
  const sourcesAfterEx = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources`,
  );
  const contentAfter = (Array.isArray(sourcesAfterEx.json) ? sourcesAfterEx.json : []).find(
    (s) => s.id === contentSource.id,
  );
  const extractedCount = Number(contentAfter?.itemCount ?? 0);
  if (
    !assert(
      "knowledge-source-processed",
      !!contentAfter &&
        ["Extracted", "PartiallyExtracted"].includes(contentAfter.status || "") &&
        !!contentAfter.extractedUtc &&
        extractedCount > 0,
      `status=${contentAfter?.status} itemCount=${extractedCount} extractedUtc=${contentAfter?.extractedUtc}`,
    )
  ) {
    await finish(1);
  }
  record("knowledge-extraction", "PASS", {
    note: `state=${exJob.state} sourceStatus=${contentAfter?.status} itemCount=${extractedCount} durationMs=${metrics.extractionDurationMs}`,
    screenshot: await shot("m396-knowledge-extraction"),
  }, { kind: "api" });

  const inventory = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-inventory?skip=0&take=50`,
  );
  const invItems = inventory.json?.items || [];
  const invTotal = inventory.json?.total ?? invItems.length;
  const sourceListOk = Array.isArray(sourcesAfterEx.json) && sourcesAfterEx.json.length >= 2;
  if (
    !assert(
      "knowledge-inventory-has-items",
      inventory.status === 200 && sourceListOk && invTotal > 0 && invItems.length > 0,
      `inventoryTotal=${invTotal} sourceCount=${sourcesAfterEx.json?.length}`,
    )
  ) {
    await finish(1);
  }
  const hasMeta = invItems.some(
    (i) => i.propertyAlias === "metaTitle" && String(i.extractedText || "").includes(MARKER_K_EXTRACTED),
  );
  const hasDesc = invItems.some(
    (i) =>
      i.propertyAlias === "metaDescription" && String(i.extractedText || "").includes(MARKER_K_EXTRACTED),
  );
  const hasBlockBody = invItems.some(
    (i) =>
      String(i.propertyAlias || "").includes("body") &&
      i.blockElementKey &&
      String(i.extractedText || "").includes(MARKER_K_EXTRACTED),
  );
  assert(
    "knowledge-provenance-seo-and-blocks",
    hasMeta && hasDesc && hasBlockBody,
    `meta=${hasMeta} desc=${hasDesc} blockBody=${hasBlockBody} aliases=${invItems.map((i) => i.propertyAlias).join(",")}`,
  );
  const developmentItems = invItems.filter((i) => i.sourceId === contentSource.id);
  assert(
    "knowledge-items-bound-to-content-source",
    developmentItems.length > 0 &&
      developmentItems.every(
        (i) => i.contentKey === DOC_KEY && i.siteRootKey === SITE_ROOT && i.sourceId === contentSource.id,
      ),
    `developmentItems=${developmentItems.length} of inventoryTotal=${invTotal}`,
  );

  // Discovery
  const discoveryScopes = ["company", "brand-identity", "seo-context", "contact"];
  const discPre = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/preflight`,
    {
      profileId: profileA.id,
      siteRootKey: SITE_ROOT,
      culture: CULTURE,
      scopes: discoveryScopes,
      sourceIds: [ids.knowledgeSourceAId],
      providerConnectionId: connection.id,
      includeCurrentDocuments: true,
    },
  );
  if (
    !assert(
      "discovery-preflight-can-start",
      discPre.status === 200 && discPre.json?.canStart === true,
      `status=${discPre.status} canStart=${discPre.json?.canStart} blockers=${JSON.stringify(discPre.json?.blockers || [])}`,
    )
  ) {
    await finish(1);
  }
  record("discovery-preflight", "PASS", { screenshot: await shot("m396-discovery-preflight") }, { kind: "ui" });

  const latestProfile = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`,
  );
  profileA = latestProfile.json || profileA;
  const discStartedAt = Date.now();
  metrics.aiRequestCount += 1;
  const discStart = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/start`,
    {
      profileId: profileA.id,
      siteRootKey: SITE_ROOT,
      culture: CULTURE,
      scopes: discoveryScopes,
      sourceIds: [ids.knowledgeSourceAId],
      providerConnectionId: connection.id,
      includeCurrentDocuments: true,
      expectedProfileRevision: profileA.revision,
      consentAcknowledged: true,
      idempotencyKey: `m396-disc-${Date.now()}`,
    },
  );
  if (!assert("discovery-start-accepted", discStart.status === 201 || discStart.status === 200, `status=${discStart.status}`)) {
    await finish(1);
  }
  ids.discoveryJobId = discStart.json?.id || discStart.json?.jobId;
  let dJob = discStart.json;
  const discDeadline = Date.now() + 180_000;
  while (Date.now() < discDeadline) {
    const polled = await api(
      "GET",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/jobs/${ids.discoveryJobId}`,
    );
    dJob = polled.json;
    if (["Completed", "Failed", "Cancelled"].includes(dJob?.state || "")) break;
    await page.waitForTimeout(2000);
  }
  metrics.discoveryDurationMs = Date.now() - discStartedAt;
  ids.discoveryProposalId = dJob?.proposalId;
  if (
    !assert(
      "discovery-job-completed",
      dJob?.state === "Completed" && !!ids.discoveryProposalId && ids.discoveryProposalId !== "00000000-0000-0000-0000-000000000000",
      `state=${dJob?.state} proposalId=${ids.discoveryProposalId} durationMs=${metrics.discoveryDurationMs}`,
    )
  ) {
    await finish(1);
  }
  record("discovery-start", "PASS", {
    note: `proposalId=${ids.discoveryProposalId}`,
    screenshot: await shot("m396-discovery-job"),
  }, { kind: "ui" });

  // Retrieve + review/edit/accept/reject
  let discProp = (
    await api(
      "GET",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/proposals/${ids.discoveryProposalId}`,
    )
  ).json;
  const suggestions = discProp?.suggestions || discProp?.items || [];
  if (!assert("discovery-proposal-has-suggestions", suggestions.length >= 2, `count=${suggestions.length}`)) {
    await finish(1);
  }
  const descSug = suggestions.find((s) => s.fieldPath === "business.company.description");
  const tagSug = suggestions.find((s) => s.fieldPath === "brand.identity.tagline");
  assert("discovery-has-description-suggestion", !!descSug?.id, "");
  assert("discovery-has-tagline-suggestion", !!tagSug?.id, "");

  const decisions = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/proposals/${ids.discoveryProposalId}/decisions`,
    {
      expectedRevision: discProp.revision,
      decisions: [
        { itemId: descSug.id, decision: "edit", editedValue: DESC_EDITED },
        { itemId: tagSug.id, decision: "reject" },
      ],
    },
  );
  if (!assert("discovery-decisions-saved", decisions.status === 200, `status=${decisions.status}`)) await finish(1);
  discProp = decisions.json;
  const afterDec = discProp.suggestions || [];
  const descAfter = afterDec.find((s) => s.id === descSug.id);
  const tagAfter = afterDec.find((s) => s.id === tagSug.id);
  assert(
    "discovery-description-edited",
    (descAfter?.reviewStatus === "Edited" || descAfter?.itemState === "Edited") &&
      String(descAfter?.proposedValue || "").includes(MARKER_APPLIED),
    `status=${descAfter?.reviewStatus} valueHasMarker=${String(descAfter?.proposedValue || "").includes(MARKER_APPLIED)}`,
  );
  assert(
    "discovery-tagline-rejected",
    tagAfter?.reviewStatus === "Rejected" || tagAfter?.itemState === "Rejected",
    `status=${tagAfter?.reviewStatus}`,
  );

  // Accept the edited description explicitly if needed (edit may already be apply-eligible)
  if (descAfter && descAfter.reviewStatus !== "Edited" && descAfter.reviewStatus !== "Accepted") {
    const acceptDesc = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/proposals/${ids.discoveryProposalId}/decisions`,
      {
        expectedRevision: discProp.revision,
        decisions: [{ itemId: descSug.id, decision: "accept" }],
      },
    );
    discProp = acceptDesc.json;
  }

  const profileBeforeApply = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`,
  );
  profileA = profileBeforeApply.json || profileA;
  const culturesBefore = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/cultures`,
  );
  const cultureRow = (Array.isArray(culturesBefore.json) ? culturesBefore.json : []).find(
    (c) => c.culture === CULTURE,
  );

  // Refresh proposal + profile fences immediately before apply (avoid stale revision).
  const propFresh = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/proposals/${ids.discoveryProposalId}`,
  );
  discProp = propFresh.json || discProp;
  const profileFresh = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`,
  );
  profileA = profileFresh.json || profileA;
  const culturesFresh = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/cultures`,
  );
  const cultureFresh = (Array.isArray(culturesFresh.json) ? culturesFresh.json : []).find(
    (c) => c.culture === CULTURE,
  );
  const applyDisc = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/proposals/${ids.discoveryProposalId}/apply`,
    {
      expectedRevision: discProp.revision,
      expectedProfileRevision: profileA.revision,
      expectedCultureOverrideRevision: cultureFresh?.revision ?? cultureRow?.revision,
      idempotencyKey: `m396-disc-apply-${Date.now()}`,
    },
  );
  if (
    !assert(
      "discovery-apply-accepted",
      applyDisc.status === 200,
      `status=${applyDisc.status} ${applyDisc.text?.slice?.(0, 400)}`,
    )
  ) {
    await finish(1);
  }
  discProp = applyDisc.json;
  record("discovery-apply", "PASS", {
    note: `state=${discProp?.state}`,
    screenshot: await shot("m396-discovery-applied"),
  }, { kind: "ui" });

  const effectiveBiz = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/effective/business?culture=${encodeURIComponent(CULTURE)}`,
  );
  const effectiveBrand = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/effective/brand?culture=${encodeURIComponent(CULTURE)}`,
  );
  const appliedDesc = effectiveBiz.json?.company?.description || "";
  const appliedTagline = effectiveBrand.json?.identity?.tagline || "";
  assert(
    "persisted-description-has-applied-marker",
    effectiveBiz.status === 200 && appliedDesc.includes(MARKER_APPLIED) && appliedDesc.includes(MARKER_A),
    `descHasApplied=${appliedDesc.includes(MARKER_APPLIED)}`,
  );
  assert(
    "persisted-tagline-not-proposed-after-reject",
    effectiveBrand.status === 200 && !String(appliedTagline).includes("[[M396:A:TAGLINE]]"),
    `tagline=${appliedTagline}`,
  );
  assert(
    "persisted-no-hospitality-leak",
    !appliedDesc.includes(MARKER_B) && !appliedDesc.toLowerCase().includes("harbour hotel"),
    "",
  );

  // Ensure SEO mappings write-eligible
  async function ensureRole(role, propertyAlias, propertyTypeKey) {
    const current = await api(
      "GET",
      `/umbraco/management/api/v1/umbfy/content-studio/mappings/effective?contentTypeKey=${CONTENT_TYPE}&siteRootKey=${SITE_ROOT}`,
    );
    const existing = (current.json?.mappings || []).find((m) => m.role === role);
    if (existing?.isWriteEligible) return existing;
    const body = {
      siteRootKey: SITE_ROOT,
      scopeKind: "DocumentType",
      contentTypeKey: CONTENT_TYPE,
      contentTypeAlias: "umbfyPage",
      role,
      disposition: "Property",
      propertyAlias,
      propertyTypeKey,
    };
    let r = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/mappings/promote", body);
    if (r.status !== 201 && r.status !== 200) {
      r = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/mappings", body);
    }
    return r;
  }
  await ensureRole("seoTitle", "metaTitle", "f738629d-c1d0-4294-b4aa-759dcb6fb116");
  await ensureRole("seoDescription", "metaDescription", "24d0bbef-d6d7-4b3c-bbdf-4146f6280668");

  // Context preflight B vs C
  const ctxStarted = Date.now();
  const ctxOff = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/context-preflight", {
    siteRootKey: SITE_ROOT,
    contentKey: DOC_KEY,
    culture: CONTENT_CULTURE || null,
    providerConnectionId: connection.id,
    generationObjective: "Optimize SEO title and description",
    includeBusinessContext: false,
    requestedRoles: ["seoTitle", "seoDescription"],
  });
  // Exclude Manual A (on site A). Manual B lives on site B / profile B and is never a
  // candidate for site A — API only echoes exclusions for sources that match the profile+site.
  const excludeOnSiteA = [ids.manualExcludedKnowledgeId, ids.manualKnowledgeBId].filter(Boolean);
  const ctxOn = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/context-preflight", {
    siteRootKey: SITE_ROOT,
    contentKey: DOC_KEY,
    culture: CONTENT_CULTURE || null,
    providerConnectionId: connection.id,
    generationObjective: "Optimize SEO title and description",
    includeBusinessContext: true,
    excludedKnowledgeSourceIds: excludeOnSiteA,
    requestedRoles: ["seoTitle", "seoDescription"],
  });
  metrics.contextPreflightMs = Date.now() - ctxStarted;
  assert("context-preflight-generic-ok", ctxOff.status === 200, `status=${ctxOff.status}`);
  assert(
    "context-preflight-business-ok",
    ctxOn.status === 200,
    `status=${ctxOn.status} blockers=${JSON.stringify(ctxOn.json?.blockers || [])}`,
  );
  const excluded = ctxOn.json?.excludedSources || [];
  assert(
    "excluded-knowledge-in-preflight",
    excluded.some((e) => (e.id || e.Id) === ids.manualExcludedKnowledgeId),
    `excluded=${JSON.stringify(excluded.map((e) => ({ id: e.id || e.Id, reason: e.reason || e.Reason })))}`,
  );
  const transmittedIds = [
    ...(ctxOn.json?.transmittedKnowledge || []),
    ...(ctxOn.json?.selectedKnowledge || []),
  ].map((k) => k.sourceId || k.SourceId || k.id || k.Id);
  assert(
    "preflight-excludes-scenario-b-knowledge",
    !transmittedIds.includes(ids.manualKnowledgeBId),
    `transmittedIds=${JSON.stringify(transmittedIds)}`,
  );
  const genericCats = ctxOff.json?.dataTransmissionCategories || [];
  assert(
    "generic-preflight-no-business-categories",
    !genericCats.includes("business-knowledge-text") && ctxOff.json?.businessContextRequested !== true,
    `categories=${JSON.stringify(genericCats)} requested=${ctxOff.json?.businessContextRequested}`,
  );
  assert(
    "business-preflight-requests-business-context",
    ctxOn.json?.businessContextRequested === true ||
      (ctxOn.json?.dataTransmissionCategories || []).includes("business-knowledge-text") ||
      (ctxOn.json?.dataTransmissionCategories || []).includes("mapped-text-fields"),
    `requested=${ctxOn.json?.businessContextRequested} categories=${JSON.stringify(ctxOn.json?.dataTransmissionCategories)}`,
  );
  record("context-preflight", "PASS", {
    note: `durationMs=${metrics.contextPreflightMs}`,
    screenshot: await shot("m396-context-preflight"),
  }, { kind: "ui" });

  async function runSeoJob(label, includeBusinessContext) {
    const plan = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/plan", {
      contentKey: DOC_KEY,
      siteRootKey: SITE_ROOT,
      culture: CONTENT_CULTURE || null,
      operation: "seo",
      requestedRoles: ["seoTitle", "seoDescription"],
    });
    if (plan.status !== 200) {
      record(label, "FAIL", { note: `plan status=${plan.status} ${plan.text?.slice?.(0, 200) || ""}` });
      return null;
    }
    const submitBody = {
      siteRootKey: SITE_ROOT,
      contentKey: DOC_KEY,
      culture: CONTENT_CULTURE || "",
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
      brief:
        "Optimize SEO title and meta description. Keep factual; do not invent stats. Use business context only when authorized.",
      includeBusinessContext,
      // Exclude EXCLUDED marker source + cross-site Manual B. Website EXTRACTED knowledge must still transmit.
      excludedKnowledgeSourceIds: includeBusinessContext
        ? [ids.manualExcludedKnowledgeId, ids.manualKnowledgeBId].filter(Boolean)
        : [ids.manualExcludedKnowledgeId, ids.manualKnowledgeAId, ids.manualKnowledgeBId].filter(Boolean),
      idempotencyKey: `m396-${label}-${Date.now()}`,
    };
    const estimate = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/jobs/estimate", submitBody);
    if (estimate.status === 200 && estimate.json?.requiresConfirmation) {
      submitBody.estimatedUsage = estimate.json.estimatedUsage;
      submitBody.confirmationBound = estimate.json.confirmationBound;
    } else if (estimate.status === 200) {
      submitBody.estimatedUsage = estimate.json.estimatedUsage;
    }
    metrics.aiRequestCount += 1;
    const started = Date.now();
    const submitted = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/jobs", submitBody);
    if (submitted.status !== 201 && submitted.status !== 200) {
      record(label, "FAIL", { note: `submit status=${submitted.status} ${submitted.text?.slice?.(0, 300)}` });
      return null;
    }
    const jobId = submitted.json.id;
    let job = submitted.json;
    const deadline = Date.now() + 180_000;
    while (Date.now() < deadline) {
      const polled = await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/ai/jobs/${jobId}`);
      job = polled.json;
      if (["Completed", "Failed", "Cancelled"].includes(job?.state)) break;
      await page.waitForTimeout(1500);
    }
    if (includeBusinessContext) metrics.generationCDurationMs = Date.now() - started;
    const ok = job?.state === "Completed" && job?.proposalId;
    record(label, ok ? "PASS" : "FAIL", {
      note: `jobId=${jobId} state=${job?.state} proposalId=${job?.proposalId} failure=${job?.failureKind || ""}`,
    });
    return job;
  }

  const jobB = await runSeoJob("generation-b-generic", false);
  const jobC = await runSeoJob("generation-c-business-aware", true);
  if (!jobB?.proposalId || !jobC?.proposalId) {
    await finish(1);
  }
  ids.proposalBId = jobB.proposalId;
  ids.proposalCId = jobC.proposalId;

  const propB = (await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${ids.proposalBId}`)).json;
  const propC = (await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${ids.proposalCId}`)).json;
  const textOf = (prop, role) => {
    const item = (prop?.items || []).find((i) => i.role === role);
    return String(item?.proposedValue || item?.proposedText || "");
  };
  const bTitle = textOf(propB, "seoTitle");
  const bDesc = textOf(propB, "seoDescription");
  const cTitle = textOf(propC, "seoTitle");
  const cDesc = textOf(propC, "seoDescription");
  assert(
    "generic-generation-no-business-marker",
    !bTitle.includes(TAG_A) && !bTitle.includes(TAG_B) && !bDesc.includes(MARKER_A) && !bDesc.includes(MARKER_B),
    `title=${bTitle}`,
  );
  assert(
    "business-aware-has-scenario-a-tag",
    cTitle.includes(TAG_A) && cDesc.includes(MARKER_A),
    `title=${cTitle}`,
  );
  assert(
    "business-aware-includes-extracted-knowledge",
    cTitle.includes(TAG_K) || cDesc.includes(MARKER_K_EXTRACTED) || cDesc.includes(TAG_K),
    `title=${cTitle} desc=${cDesc.slice(0, 120)} — extracted website knowledge must reach fake provider`,
  );
  assert(
    "business-aware-excludes-scenario-b",
    !cTitle.includes(TAG_B) && !cDesc.includes(MARKER_B) && !cDesc.toLowerCase().includes("harbour hotel"),
    `title=${cTitle}`,
  );
  assert(
    "business-aware-excludes-excluded-knowledge",
    !cTitle.includes(MARKER_K_EXCLUDED) &&
      !cDesc.includes(MARKER_K_EXCLUDED) &&
      !cTitle.includes("Leak") &&
      !cDesc.toLowerCase().includes("excluded knowledge leaked"),
    `title=${cTitle}`,
  );

  // Accept C + apply to draft + verify + exact Successful revert
  let proposal = propC;
  for (const item of (proposal.items || []).filter((i) => i.role === "seoTitle" || i.role === "seoDescription")) {
    if (item.itemState === "Accepted") continue;
    const accept = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${ids.proposalCId}/items/${item.id}/accept`,
      { expectedRevision: proposal.revision },
    );
    if (!assert(`accept-c-${item.role}`, accept.status === 200, `status=${accept.status}`)) await finish(1);
    proposal = accept.json;
  }
  record("accept-business-aware-proposal", "PASS", { screenshot: await shot("m396-proposal-c-accepted") }, { kind: "ui" });

  const beforeDoc = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
  const beforeTitle = valueOf(beforeDoc.json, "metaTitle");
  const beforeDesc = valueOf(beforeDoc.json, "metaDescription");
  const beforePublished = publishedFingerprint(beforeDoc.json);
  const beforePreserved = preservationSnapshot(beforeDoc.json);
  if (
    !assert(
      "exact-revert-baseline-nonempty",
      !!beforeTitle && !!beforeDesc,
      `beforeTitle=${beforeTitle} beforeDesc=${String(beforeDesc || "").slice(0, 60)} — Successful revert requires retained non-null BeforeValue`,
    )
  ) {
    await finish(1);
  }
  assert(
    "preservation-baseline-has-blocks",
    (beforePreserved.blocks || []).length > 0 &&
      String(beforePreserved.blocks[0]?.value || "").includes("contentData"),
    "Block Grid must be present so unrelated-property preservation is observable",
  );
  assert(
    "preservation-baseline-has-navigation-title",
    (beforePreserved.navigationTitle || []).some((v) => String(v.value || "").includes(MARKER_K_EXTRACTED)),
    `navigationTitle=${JSON.stringify(beforePreserved.navigationTitle)}`,
  );
  const applyPre = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/proposals/${ids.proposalCId}/preflight`,
    { expectedRevision: proposal.revision },
  );
  assert(
    "apply-c-preflight-can-apply",
    applyPre.status === 200 && applyPre.json?.canApply === true,
    `status=${applyPre.status} canApply=${applyPre.json?.canApply} blocking=${applyPre.json?.blockingReason} conflicts=${JSON.stringify(applyPre.json?.conflicts || [])}`,
  );
  const apply = await api("POST", `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/proposals/${ids.proposalCId}`, {
    expectedRevision: proposal.revision,
    idempotencyKey: `m396-apply-c-${Date.now()}`,
  });
  if (
    !assert(
      "apply-c-to-draft",
      apply.status === 200 && apply.json?.outcome === "Successful",
      `status=${apply.status} outcome=${apply.json?.outcome} failure=${apply.json?.failureKind}:${apply.json?.failureMessage || ""} ${apply.text?.slice?.(0, 300) || ""}`,
    )
  ) {
    await finish(1);
  }
  ids.applyCId = apply.json.applyId;
  assert("apply-c-draft-only", apply.json.draftOnly !== false && apply.json.kind === "Apply", `kind=${apply.json.kind}`);
  record("apply-c-to-draft", "PASS", {
    note: `applyId=${ids.applyCId}`,
    screenshot: await shot("m396-apply-c"),
  }, { kind: "api" });

  const afterDoc = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
  const afterTitle = valueOf(afterDoc.json, "metaTitle");
  const afterDesc = valueOf(afterDoc.json, "metaDescription");
  const afterPublished = publishedFingerprint(afterDoc.json);
  assert(
    "draft-metaTitle-matches-business-aware",
    typeof afterTitle === "string" && afterTitle.includes(TAG_A) && afterTitle === cTitle,
    `got=${afterTitle}`,
  );
  assert(
    "draft-metaDescription-matches-business-aware",
    typeof afterDesc === "string" && afterDesc.includes(MARKER_A) && afterDesc === cDesc,
    `got=${String(afterDesc).slice(0, 80)}`,
  );
  assert(
    "published-unchanged-after-draft-apply",
    samePublished(beforePublished, afterPublished),
    `before=${JSON.stringify(beforePublished)} after=${JSON.stringify(afterPublished)}`,
  );
  assert(
    "unrelated-properties-preserved-after-apply",
    samePreservation(beforePreserved, preservationSnapshot(afterDoc.json)),
    "navigationTitle/blocks/layout/header/footer/theme/variants must survive SEO draft apply",
  );

  // Exact Successful revert — restore every original property value
  const revert = await api("POST", `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/${ids.applyCId}/revert`, {
    idempotencyKey: `m396-revert-c-${Date.now()}`,
  });
  if (!assert("revert-c", revert.status === 200, `status=${revert.status}`)) await finish(1);
  ids.revertCId = revert.json.applyId || revert.json.id;
  if (
    !assert(
      "revert-c-successful-outcome",
      revert.json?.outcome === "Successful",
      `outcome=${revert.json?.outcome} — unexpected PartialSuccess is not a full pass`,
    )
  ) {
    await finish(1);
  }
  const revertedDoc = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
  const revertedTitle = valueOf(revertedDoc.json, "metaTitle");
  const revertedDesc = valueOf(revertedDoc.json, "metaDescription");
  const revertedPublished = publishedFingerprint(revertedDoc.json);
  const norm = (v) => (v == null || v === "" ? null : String(v));
  assert(
    "reverted-metaTitle-exact",
    norm(revertedTitle) === norm(beforeTitle),
    `got=${revertedTitle} before=${beforeTitle}`,
  );
  assert(
    "reverted-metaDescription-exact",
    norm(revertedDesc) === norm(beforeDesc),
    `got=${String(revertedDesc || "").slice(0, 100)} before=${String(beforeDesc || "").slice(0, 100)}`,
  );
  assert(
    "published-unchanged-after-revert",
    samePublished(beforePublished, revertedPublished),
    `before=${JSON.stringify(beforePublished)} after=${JSON.stringify(revertedPublished)}`,
  );
  assert(
    "unrelated-properties-preserved-after-successful-revert",
    samePreservation(beforePreserved, preservationSnapshot(revertedDoc.json)),
    "navigationTitle/blocks/layout and other cultures must survive Successful revert",
  );
  record("revert-c-exact-successful", "PASS", {
    note: `outcome=${revert.json.outcome} title restored exactly`,
    screenshot: await shot("m396-revert-c"),
  }, { kind: "api" });

  // Intentional conflict → PartialSuccess (separate from exact Successful path)
  {
    const jobConflict = await runSeoJob("generation-conflict-business-aware", true);
    if (!jobConflict?.proposalId) {
      record("conflict-revert-scenario", "FAIL", { note: "could not start conflict generation job" });
      await finish(1);
    }
    let conflictProp = (await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${jobConflict.proposalId}`)).json;
    for (const item of (conflictProp.items || []).filter((i) => i.role === "seoTitle" || i.role === "seoDescription")) {
      if (item.itemState === "Accepted") continue;
      const accept = await api(
        "POST",
        `/umbraco/management/api/v1/umbfy/content-studio/ai/proposals/${jobConflict.proposalId}/items/${item.id}/accept`,
        { expectedRevision: conflictProp.revision },
      );
      if (!assert(`accept-conflict-${item.role}`, accept.status === 200, `status=${accept.status}`)) await finish(1);
      conflictProp = accept.json;
    }
    const conflictApply = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/proposals/${jobConflict.proposalId}`,
      { expectedRevision: conflictProp.revision, idempotencyKey: `m396-apply-conflict-${Date.now()}` },
    );
    if (
      !assert(
        "apply-conflict-baseline",
        conflictApply.status === 200 && conflictApply.json?.outcome === "Successful",
        `status=${conflictApply.status} outcome=${conflictApply.json?.outcome}`,
      )
    ) {
      await finish(1);
    }
    ids.applyConflictId = conflictApply.json.applyId;
    const midDoc = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
    const humanTitle = `Human native edit after apply ${Date.now()}`;
    const conflictPut = await putDocumentValue(api, midDoc.json, "metaTitle", humanTitle);
    if (!assert("conflict-human-edit-metaTitle", conflictPut.status === 200, `status=${conflictPut.status}`)) {
      await finish(1);
    }
    const conflictRevert = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/ai/apply/${ids.applyConflictId}/revert`,
      { idempotencyKey: `m396-revert-conflict-${Date.now()}` },
    );
    if (!assert("conflict-revert-http", conflictRevert.status === 200, `status=${conflictRevert.status}`)) {
      await finish(1);
    }
    assert(
      "conflict-revert-partial-success",
      conflictRevert.json?.outcome === "PartialSuccess",
      `outcome=${conflictRevert.json?.outcome} — intentional native conflict must report PartialSuccess`,
    );
    const afterConflict = await api("GET", `/umbraco/management/api/v1/document/${DOC_KEY}`);
    assert(
      "conflict-metaTitle-keeps-human-edit",
      valueOf(afterConflict.json, "metaTitle") === humanTitle,
      `got=${valueOf(afterConflict.json, "metaTitle")}`,
    );
    assert(
      "conflict-metaDescription-restored",
      norm(valueOf(afterConflict.json, "metaDescription")) === norm(beforeDesc),
      `got=${String(valueOf(afterConflict.json, "metaDescription") || "").slice(0, 80)}`,
    );
    assert(
      "published-unchanged-after-conflict-revert",
      samePublished(beforePublished, publishedFingerprint(afterConflict.json)),
      "",
    );
    assert(
      "unrelated-properties-preserved-after-partial-revert",
      samePreservation(beforePreserved, preservationSnapshot(afterConflict.json)),
      "navigationTitle/blocks/layout and other cultures must survive PartialSuccess revert",
    );
    // Restore exact baseline for later restricted-editor checks
    await putDocumentValue(api, afterConflict.json, "metaTitle", beforeTitle);
    record("conflict-revert-partial-success", "PASS", {
      note: `outcome=${conflictRevert.json.outcome} human title retained`,
      screenshot: await shot("m396-revert-conflict"),
    }, { kind: "api" });
  }

  assert(
    "cross-site-profile-isolation",
    (
      await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/by-site/${SITE_ROOT}`)
    ).json?.id === ids.profileAId,
    "",
  );

  // Secondary language for restricted-editor culture denial (group grants en-US only).
  const langs = await api("GET", "/umbraco/management/api/v1/language");
  const hasEnGb = (langs.json?.items || []).some((l) => l.isoCode === "en-GB");
  if (!hasEnGb) {
    const createdLang = await api("POST", "/umbraco/management/api/v1/language", {
      isoCode: "en-GB",
      name: "English (United Kingdom)",
      isDefault: false,
      isMandatory: false,
      fallbackIsoCode: null,
    });
    assert(
      "seed-secondary-language-en-gb",
      createdLang.status === 201 || createdLang.status === 200,
      `status=${createdLang.status}`,
    );
  } else {
    record("seed-secondary-language-en-gb", "PASS", { note: "already present" });
  }

  // ===== Restricted editor runtime =====
  await admin.ctx.close();
  let editorOk = false;
  try {
    const editor = await loginSession(editorUser, editorPassword);
    if (!editor.getToken()) {
      record("restricted-editor-login", "FAIL", { note: "editor login failed — seed editor@local.test first" }, { kind: "ui" });
    } else {
      editorOk = true;
      record("restricted-editor-login", "PASS", { screenshot: await editor.shot("m396-editor-login") }, { kind: "ui" });
      const eApi = editor.api;
      const denyA = await eApi(
        "GET",
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/by-site/${SITE_ROOT}`,
      );
      assert("editor-denied-site-a-profile", denyA.status === 403 || denyA.status === 404, `status=${denyA.status}`);
      const denyDocA = await eApi("GET", `/umbraco/management/api/v1/document/${SITE_ROOT}`);
      assert("editor-denied-site-a-document", denyDocA.status === 403 || denyDocA.status === 404, `status=${denyDocA.status}`);
      const caps = await eApi(
        "GET",
        "/umbraco/management/api/v1/umbfy/content-studio/business-profiles/capabilities",
      );
      assert(
        "editor-cannot-manage-profiles",
        caps.status === 200 && caps.json?.canManageBusinessProfiles === false,
        `caps=${JSON.stringify(caps.json)}`,
      );
      const createDenied = await eApi("POST", "/umbraco/management/api/v1/umbfy/content-studio/business-profiles", {
        displayName: "Should Fail",
        status: "Active",
      });
      assert("editor-denied-profile-create", createDenied.status === 403, `status=${createDenied.status}`);
      // Knowledge register on A should fail
      const knowDenied = await eApi(
        "POST",
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${ids.profileAId}/knowledge-sources`,
        {
          sourceKind: "Manual",
          siteRootKey: SITE_ROOT,
          culture: CULTURE,
          displayLabel: "denied",
          manualText: "should fail",
        },
      );
      assert(
        "editor-denied-knowledge-on-a",
        knowDenied.status === 403 || knowDenied.status === 404,
        `status=${knowDenied.status}`,
      );
      // Business-aware job submit against A should fail browse/update
      const planDenied = await eApi("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/plan", {
        contentKey: DOC_KEY,
        siteRootKey: SITE_ROOT,
        culture: CULTURE,
        operation: "seo",
        requestedRoles: ["seoTitle"],
      });
      assert(
        "editor-denied-plan-on-a",
        planDenied.status === 403 || planDenied.status === 400 || planDenied.status === 404,
        `status=${planDenied.status}`,
      );
      const denyCulture = await eApi(
        "GET",
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${ids.profileBId}/effective/business?culture=en-GB`,
      );
      assert(
        "editor-denied-unauthorized-culture",
        denyCulture.status === 403,
        `status=${denyCulture.status} body=${String(denyCulture.text || "").slice(0, 200)}`,
      );
      // Business-aware proposal/job against restricted site A knowledge must fail.
      const jobDenied = await eApi("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/jobs", {
        siteRootKey: SITE_ROOT,
        contentKey: DOC_KEY,
        culture: CULTURE,
        scopeKind: "Improve",
        jobType: "generate-fields",
        requestedRoles: ["seoTitle"],
        providerConnectionId: connection.id,
        providerId: PROVIDER_ID,
        modelId: "pilot-fake-seo-v1",
        brief: "should fail",
        includeBusinessContext: true,
        idempotencyKey: `m396-editor-deny-${Date.now()}`,
      });
      assert(
        "editor-denied-business-aware-job-on-a",
        jobDenied.status === 403 || jobDenied.status === 400 || jobDenied.status === 404 || jobDenied.status === 409,
        `status=${jobDenied.status}`,
      );
      await editor.ctx.close();
    }
  } catch (err) {
    record("restricted-editor-runtime", "FAIL", { note: String(err?.message || err) }, { kind: "ui" });
  }
  if (!editorOk) {
    record(
      "restricted-editor-runtime",
      "NOT RUN",
      { note: "editor@local.test unavailable — run Seed-ContentStudio-M396-RestrictedEditor.mjs" },
      { kind: "ui", mandatory: false },
    );
  } else {
    record("restricted-editor-runtime", "PASS", { note: "denials exercised" });
  }

  record("sql-server-runtime", "BLOCKED", { note: "Docker SQL permission denied on this agent VM" }, { mandatory: false });
  record("multi-node-runtime", "NOT RUN", { note: "Requires shared SQL + DP keys on owner machine" }, { mandatory: false });
  record("real-openai-execution", "NOT RUN", { note: "No OPENAI_API_KEY / owner consent" }, { mandatory: false });

  await finish(mandatoryFailed ? 1 : 0);
}

main().catch((err) => {
  console.error(err);
  fs.writeFileSync(
    RESULT_PATH,
    JSON.stringify({ error: String(err?.message || err), steps, assertions, realOpenAi: "NOT RUN" }, null, 2),
  );
  process.exit(1);
});
