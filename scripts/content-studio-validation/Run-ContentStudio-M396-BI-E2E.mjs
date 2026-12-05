#!/usr/bin/env node
/**
 * M3.9.6 unpaid BI + discovery + context-intelligence E2E on the pilot host (fake AI).
 * Does NOT call api.openai.com. Does NOT print passwords, tokens, prompts, or credentials.
 *
 * Env: QA_PASSWORD / UMBFY_CI_ADMIN_PASSWORD, QA_BACKOFFICE, CS_M396_EVIDENCE, CS_M396_RESULT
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

let SITE_ROOT = process.env.CS_PILOT_SITE_ROOT || "";
let DOC_KEY = process.env.CS_PILOT_DOC_KEY || "";
let SITE_ROOT_B = process.env.CS_PILOT_SITE_ROOT_B || "";
const CULTURE = process.env.CS_PILOT_CULTURE || "en-US";
const PROVIDER_ID = "umbfy.contentstudio.ai.pilot-fake";
const SENTINEL = "http://127.0.0.1:9";

const DOC_EVIDENCE = path.join(REPO, "docs/packages/ContentStudio/media/m396");
const ARTIFACT_EVIDENCE =
  process.env.CS_M396_EVIDENCE || "/opt/cursor/artifacts/content-studio-m396";
const RESULT_PATH = process.env.CS_M396_RESULT || "/tmp/cs-m396-bi-e2e-result.json";

fs.mkdirSync(DOC_EVIDENCE, { recursive: true });
fs.mkdirSync(ARTIFACT_EVIDENCE, { recursive: true });

const steps = [];
const ids = {};
const metrics = { aiRequestCount: 0, extractionDurationMs: null, discoveryDurationMs: null, contextPreflightMs: null };
let stepNo = 0;

function record(name, status, detail = {}) {
  const row = { step: ++stepNo, name, status, ...detail };
  steps.push(row);
  const mark = status === "PASS" ? "✓" : status === "FAIL" ? "✗" : "·";
  console.log(`${mark} [${status}] ${name}${detail.note ? ` — ${detail.note}` : ""}`);
  return row;
}

const scenarioA = {
  displayName: "UMBFY Digital (pilot Scenario A)",
  business: {
    schemaVersion: "content-studio-business-document-v1",
    company: {
      companyName: "UMBFY",
      industry: "Technology",
      categories: ["Digital services", "Umbraco CMS"],
      description:
        "Synthetic pilot profile for UMBFY technology and digital services. No invented customers, certifications, revenue, or project statistics.",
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
          text: "UMBFY Content Studio is an Umbraco package under active pilot validation.",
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
      description:
        "Synthetic hospitality pilot unrelated to UMBFY technology. Used to prove cross-business isolation.",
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
      targetAudiences: [{ name: "Weekend travellers", description: "Couples and small groups seeking coastal quiet." }],
      industriesServed: ["Hospitality"],
    },
    markets: { countries: ["Synthetic"], regions: ["Coastal pilot"] },
    positioning: {
      differentiators: ["Harbour-facing rooms", "Slow mornings"],
      businessObjectives: ["Validate isolation from tech Scenario A"],
      marketingObjectives: ["Keep hospitality voice distinct"],
    },
    claims: {
      verifiedFacts: [{ text: "Harbour Hotel is a synthetic hospitality fixture for Content Studio pilots.", notes: "Synthetic" }],
      approvedClaims: [{ text: "Rooms overlook a fictional harbour used only in tests.", notes: "Synthetic" }],
      prohibitedClaims: [{ text: "Do not claim Michelin stars, real booking volume, or UMBFY affiliations.", notes: "Guardrail" }],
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
      milestone: "M3.9.6",
      baseUrl: BO,
      providerId: PROVIDER_ID,
      packageHint: "0.3.20 / schema 13",
      ids,
      metrics,
      steps,
      realOpenAi: "NOT RUN",
      exitCode: code,
      finishedUtc: new Date().toISOString(),
    };
    fs.writeFileSync(RESULT_PATH, JSON.stringify(summary, null, 2));
    fs.copyFileSync(RESULT_PATH, path.join(ARTIFACT_EVIDENCE, "m396-bi-e2e-result.json"));
    console.log(`\nWrote ${RESULT_PATH}`);
    await browser.close();
    process.exit(code);
  }

  // --- Login ---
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
  await page.waitForTimeout(1200);
  record("login-capture-bearer", "PASS", { screenshot: await shot("m396-login") });

  // Discover Scenario A/B roots when not provided via env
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
      } else {
        DOC_KEY = SITE_ROOT;
      }
    }
    ids.siteRootKey = SITE_ROOT;
    ids.siteRootBKey = SITE_ROOT_B || null;
    ids.docKey = DOC_KEY;
    if (!SITE_ROOT || !DOC_KEY) {
      record("discover-pilot-sites", "FAIL", { note: `site=${SITE_ROOT} doc=${DOC_KEY}` });
      await finish(1);
      return;
    }
    record("discover-pilot-sites", "PASS", {
      note: `A=${SITE_ROOT} B=${SITE_ROOT_B || "none"} doc=${DOC_KEY}`,
    });
  }

  // Theme screenshots (light default + dark if toggle exists)
  const darkToggle = page.locator('[aria-label*="dark" i], button:has-text("Dark"), uui-button:has-text("Dark")').first();
  if (await darkToggle.isVisible({ timeout: 2000 }).catch(() => false)) {
    await darkToggle.click().catch(() => {});
    await page.waitForTimeout(800);
    record("screenshot-dark-theme", "PASS", { screenshot: await shot("m396-dark-content") });
    const lightToggle = page.locator('[aria-label*="light" i], button:has-text("Light"), uui-button:has-text("Light")').first();
    if (await lightToggle.isVisible({ timeout: 2000 }).catch(() => false)) {
      await lightToggle.click().catch(() => {});
    }
  } else {
    record("screenshot-dark-theme", "NOT RUN", { note: "theme toggle not found in backoffice chrome" });
  }
  record("screenshot-light-theme", "PASS", { screenshot: await shot("m396-light-content") });

  // --- Ensure pilot-fake connection ---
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
    if (created.status !== 201 && created.status !== 200) {
      record("ensure-pilot-fake-connection", "FAIL", { note: `status=${created.status}` });
      await finish(1);
      return;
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

  // Consent including business-knowledge-text
  const consentList = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/ai/consent?connectionId=${connection.id}&siteRootKey=${SITE_ROOT}`,
  );
  const consents = Array.isArray(consentList.json) ? consentList.json : [];
  let active = consents.find((c) => !c.revokedUtc && !c.invalidatedReason);
  const needed = ["mapped-text-fields", "brief-text", "semantic-guidance", "business-knowledge-text"];
  const hasBiz =
    active &&
    Array.isArray(active.dataCategories) &&
    needed.every((c) => active.dataCategories.includes(c) || active.dataCategories.includes(c));
  if (!active || !hasBiz) {
    if (active?.id) {
      const rev = active.revision ?? 1;
      const revoked = await api(
        "POST",
        `/umbraco/management/api/v1/umbfy/content-studio/ai/consent/${active.id}/revoke?expectedRevision=${rev}`,
      );
      if (revoked.status !== 200 && revoked.status !== 204) {
        record("grant-bi-consent", "FAIL", {
          note: `revoke status=${revoked.status} ${revoked.text?.slice?.(0, 200)}`,
        });
        await finish(1);
        return;
      }
    }
    const grant = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/consent", {
      connectionId: connection.id,
      siteRootKey: SITE_ROOT,
      dataCategories: needed,
      policyVersion: "content-studio-transmission-consent-v1",
      acknowledged: true,
    });
    if (grant.status !== 201 && grant.status !== 200) {
      record("grant-bi-consent", "FAIL", { note: `status=${grant.status} ${grant.text?.slice?.(0, 300)}` });
      await finish(1);
      return;
    }
    ids.consentId = grant.json?.id;
  } else {
    ids.consentId = active.id;
  }
  record("grant-bi-consent", "PASS", { note: `consentId=${ids.consentId}` });

  // --- Scenario A profile ---
  const bySite = await api("GET", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/by-site/${SITE_ROOT}`);
  let profileA = bySite.status === 200 ? bySite.json : null;
  if (!profileA) {
    const createdA = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/business-profiles", {
      displayName: scenarioA.displayName,
      status: "Active",
      business: scenarioA.business,
      brand: scenarioA.brand,
    });
    if (createdA.status !== 201 && createdA.status !== 200) {
      record("create-scenario-a-profile", "FAIL", {
        note: `status=${createdA.status} ${createdA.text?.slice?.(0, 400)}`,
      });
      await finish(1);
      return;
    }
    profileA = createdA.json;
    const assign = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/assignments`,
      { siteRootKey: SITE_ROOT },
    );
    if (assign.status !== 200 && assign.status !== 201) {
      record("assign-scenario-a-site", "FAIL", { note: `status=${assign.status} ${assign.text?.slice?.(0, 300)}` });
      await finish(1);
      return;
    }
    ids.assignmentAId = assign.json?.id;
  } else {
    // Ensure Active + refresh synthetic facts
    if (profileA.status !== "Active") {
      await api("PUT", `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`, {
        displayName: scenarioA.displayName,
        status: "Active",
        business: scenarioA.business,
        expectedRevision: profileA.revision,
      });
      const refreshed = await api(
        "GET",
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`,
      );
      profileA = refreshed.json || profileA;
    }
  }
  ids.profileAId = profileA.id;
  ids.profileARevision = profileA.revision;
  await page.goto(BO + "/umbraco/section/settings", { waitUntil: "domcontentloaded" }).catch(() => {});
  await page.waitForTimeout(1500);
  record("create-scenario-a-profile", "PASS", {
    note: `profileId=${profileA.id}`,
    screenshot: await shot("m396-bi-scenario-a"),
  });

  // Culture override (synthetic en-US patch)
  const cultures = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/cultures`,
  );
  const cultureList = Array.isArray(cultures.json) ? cultures.json : [];
  const existingCulture = cultureList.find((c) => (c.culture || c.Culture) === CULTURE);
  const cultureWrite = await api(
    "PUT",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/cultures`,
    {
      culture: CULTURE,
      expectedRevision: existingCulture?.revision ?? existingCulture?.Revision ?? undefined,
      business: {
        ...scenarioA.business,
        company: {
          ...scenarioA.business.company,
          description: "en-US culture override: synthetic UMBFY digital services pilot profile.",
        },
      },
    },
  );
  record(
    "culture-override-en-us",
    cultureWrite.status === 200 || cultureWrite.status === 201 ? "PASS" : "FAIL",
    { note: `status=${cultureWrite.status} ${cultureWrite.text?.slice?.(0, 200) || ""}` },
  );

  // --- Scenario B profile (unassigned or second site if present) ---
  const listProfiles = await api("GET", "/umbraco/management/api/v1/umbfy/content-studio/business-profiles");
  const profiles = Array.isArray(listProfiles.json)
    ? listProfiles.json
    : listProfiles.json?.items || listProfiles.json?.profiles || [];
  let profileB = (Array.isArray(profiles) ? profiles : []).find(
    (p) => (p.displayName || "").includes("Harbour Hotel"),
  );
  if (!profileB) {
    const createdB = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/business-profiles", {
      displayName: scenarioB.displayName,
      status: "Active",
      business: scenarioB.business,
      brand: scenarioB.brand,
    });
    if (createdB.status !== 201 && createdB.status !== 200) {
      record("create-scenario-b-profile", "FAIL", {
        note: `status=${createdB.status} ${createdB.text?.slice?.(0, 400)}`,
      });
      await finish(1);
      return;
    }
    profileB = createdB.json;
  }
  ids.profileBId = profileB.id;
  if (SITE_ROOT_B) {
    const bySiteB = await api(
      "GET",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/by-site/${SITE_ROOT_B}`,
    );
    if (bySiteB.status === 200 && bySiteB.json?.id === profileB.id) {
      ids.assignmentBId = "existing";
      record("assign-scenario-b-site", "PASS", { note: `already assigned site=${SITE_ROOT_B}` });
    } else {
      const assignB = await api(
        "POST",
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileB.id}/assignments`,
        { siteRootKey: SITE_ROOT_B },
      );
      ids.assignmentBId = assignB.json?.id;
      record(
        "assign-scenario-b-site",
        assignB.status === 200 || assignB.status === 201 ? "PASS" : "FAIL",
        { note: `status=${assignB.status} site=${SITE_ROOT_B}` },
      );
    }
  } else {
    record("assign-scenario-b-site", "NOT RUN", { note: "no second site root" });
  }
  // Manual knowledge for Scenario B
  const sourcesB = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileB.id}/knowledge-sources`,
  );
  const sourceListB = Array.isArray(sourcesB.json) ? sourcesB.json : sourcesB.json?.items || [];
  let manualExisting = (Array.isArray(sourceListB) ? sourceListB : []).find(
    (s) => (s.sourceKind || s.SourceKind) === "Manual",
  );
  let manualB = { status: 200, json: manualExisting };
  if (!manualExisting) {
    manualB = await api(
      "POST",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileB.id}/knowledge-sources`,
      {
        sourceKind: "Manual",
        siteRootKey: SITE_ROOT_B || SITE_ROOT,
        culture: CULTURE,
        displayLabel: "Harbour Hotel synthetic brochure",
        manualText:
          "Harbour Hotel offers quiet harbour-facing rooms and a breakfast terrace. Synthetic pilot content only. No Michelin claims. Unrelated to UMBFY technology.",
      },
    );
  }
  record(
    "create-scenario-b-profile",
    manualB.status === 201 || manualB.status === 200 || profileB?.id ? "PASS" : "FAIL",
    {
      note: `profileId=${profileB.id} manualKnowledge=${manualB.status}`,
      screenshot: await shot("m396-bi-scenario-b"),
    },
  );
  if (manualB.json?.id) ids.manualKnowledgeBId = manualB.json.id;

  // --- Knowledge source + extraction (Scenario A) ---
  const sources = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources`,
  );
  const sourceList = Array.isArray(sources.json) ? sources.json : sources.json?.items || [];
  let contentSource = (Array.isArray(sourceList) ? sourceList : []).find(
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
        displayLabel: "Umbraco Development (pilot)",
      },
    );
    if (reg.status !== 201 && reg.status !== 200) {
      record("register-knowledge-source", "FAIL", { note: `status=${reg.status} ${reg.text?.slice?.(0, 300)}` });
      await finish(1);
      return;
    }
    contentSource = reg.json;
  }
  ids.knowledgeSourceAId = contentSource.id;
  record("register-knowledge-source", "PASS", { note: `sourceId=${contentSource.id}` });

  const extractStartedAt = Date.now();
  const preflightEx = await api(
    "POST",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources/extraction/preflight`,
    {
      siteRootKey: SITE_ROOT,
      culture: CULTURE,
      contentKeys: [DOC_KEY],
      includeDescendants: false,
      sourceIds: [contentSource.id],
    },
  );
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
  if (startEx.status !== 201 && startEx.status !== 200) {
    record("knowledge-extraction", "FAIL", {
      note: `preflight=${preflightEx.status} start=${startEx.status} ${startEx.text?.slice?.(0, 400)}`,
    });
  } else {
    ids.extractionJobId = startEx.json?.id;
    let exJob = startEx.json;
    const deadline = Date.now() + 120_000;
    while (Date.now() < deadline) {
      const polled = await api(
        "GET",
        `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-sources/extraction/jobs/${ids.extractionJobId}`,
      );
      exJob = polled.json;
      if (["Completed", "Failed", "Cancelled", "PartialSuccess"].includes(exJob?.state || exJob?.State)) break;
      await page.waitForTimeout(1500);
    }
    metrics.extractionDurationMs = Date.now() - extractStartedAt;
    const state = exJob?.state || exJob?.State;
    record(state === "Completed" || state === "PartialSuccess" ? "knowledge-extraction" : "knowledge-extraction", state === "Completed" || state === "PartialSuccess" ? "PASS" : "FAIL", {
      note: `state=${state} durationMs=${metrics.extractionDurationMs}`,
      screenshot: await shot("m396-knowledge-extraction"),
    });
  }

  // Inventory freshness
  const inventory = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/knowledge-inventory`,
  );
  record(
    "knowledge-inventory",
    inventory.status === 200 ? "PASS" : "FAIL",
    { note: `status=${inventory.status}` },
  );

  // --- Discovery preflight + start (fake AI) ---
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
  record(
    "discovery-preflight",
    discPre.status === 200 ? "PASS" : "FAIL",
    {
      note: `status=${discPre.status} canStart=${discPre.json?.canStart} blockers=${JSON.stringify(discPre.json?.blockers || [])}`,
      screenshot: await shot("m396-discovery-preflight"),
    },
  );

  if (discPre.status === 200 && discPre.json?.canStart) {
    const discStartedAt = Date.now();
    metrics.aiRequestCount += 1;
    const latest = await api(
      "GET",
      `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}`,
    );
    const revision = latest.json?.revision ?? profileA.revision;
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
        expectedProfileRevision: revision,
        consentAcknowledged: true,
        idempotencyKey: `m396-disc-${Date.now()}`,
      },
    );
    if (discStart.status !== 201 && discStart.status !== 200) {
      record("discovery-start", "FAIL", { note: `status=${discStart.status} ${discStart.text?.slice?.(0, 400)}` });
    } else {
      ids.discoveryJobId = discStart.json?.id || discStart.json?.jobId;
      let dJob = discStart.json;
      const deadline = Date.now() + 180_000;
      while (Date.now() < deadline) {
        const polled = await api(
          "GET",
          `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/jobs/${ids.discoveryJobId}`,
        );
        dJob = polled.json;
        const st = dJob?.state || dJob?.State;
        if (["Completed", "Failed", "Cancelled"].includes(st)) break;
        await page.waitForTimeout(2000);
      }
      metrics.discoveryDurationMs = Date.now() - discStartedAt;
      const st = dJob?.state || dJob?.State;
      ids.discoveryProposalId = dJob?.proposalId || dJob?.ProposalId;
      record(st === "Completed" ? "discovery-start" : "discovery-start", st === "Completed" ? "PASS" : "FAIL", {
        note: `state=${st} proposalId=${ids.discoveryProposalId || "none"} durationMs=${metrics.discoveryDurationMs}`,
        screenshot: await shot("m396-discovery-job"),
      });

      if (ids.discoveryProposalId) {
        const prop = await api(
          "GET",
          `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/${profileA.id}/discovery/proposals/${ids.discoveryProposalId}`,
        );
        record(
          "discovery-proposal-review",
          prop.status === 200 ? "PASS" : "FAIL",
          { note: `status=${prop.status} items=${prop.json?.items?.length ?? prop.json?.suggestions?.length}` },
        );
      } else {
        record("discovery-proposal-review", "NOT RUN", { note: "no proposal id from discovery job" });
      }
    }
  } else {
    record("discovery-start", "BLOCKED", { note: "preflight canStart=false" });
    record("discovery-proposal-review", "NOT RUN", { note: "discovery not started" });
  }

  // --- Context intelligence preflight (generic vs business-aware) ---
  const ctxStarted = Date.now();
  const ctxOff = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/context-preflight", {
    siteRootKey: SITE_ROOT,
    contentKey: DOC_KEY,
    culture: CULTURE,
    providerConnectionId: connection.id,
    generationObjective: "Optimize SEO title and description",
    includeBusinessContext: false,
    requestedRoles: ["seoTitle", "seoDescription"],
  });
  const ctxOn = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/context-preflight", {
    siteRootKey: SITE_ROOT,
    contentKey: DOC_KEY,
    culture: CULTURE,
    providerConnectionId: connection.id,
    generationObjective: "Optimize SEO title and description",
    includeBusinessContext: true,
    excludedKnowledgeSourceIds: ids.manualKnowledgeBId ? [ids.manualKnowledgeBId] : [],
    requestedRoles: ["seoTitle", "seoDescription"],
  });
  metrics.contextPreflightMs = Date.now() - ctxStarted;
  await page.goto(
    `${BO}/umbraco/section/content/workspace/document/edit/${DOC_KEY}/invariant/view/content-studio-ai-studio`,
  );
  await page.waitForTimeout(2500);
  record(
    "context-preflight-generic",
    ctxOff.status === 200 ? "PASS" : "FAIL",
    { note: `status=${ctxOff.status} blockers=${JSON.stringify(ctxOff.json?.blockers || [])}` },
  );
  record(
    "context-preflight-business-aware",
    ctxOn.status === 200 ? "PASS" : "FAIL",
    {
      note: `status=${ctxOn.status} canProceed=${ctxOn.json?.canProceed ?? ctxOn.json?.ready} blockers=${JSON.stringify(ctxOn.json?.blockers || [])} durationMs=${metrics.contextPreflightMs}`,
      screenshot: await shot("m396-context-preflight"),
    },
  );

  // --- Business-aware Optimize SEO (fake AI) vs generic ---
  async function runSeoJob(label, includeBusinessContext) {
    const plan = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/workspace/plan", {
      contentKey: DOC_KEY,
      siteRootKey: SITE_ROOT,
      operation: "seo",
      requestedRoles: ["seoTitle", "seoDescription"],
    });
    if (plan.status !== 200) {
      record(label, "FAIL", { note: `plan status=${plan.status}` });
      return null;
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
      brief:
        "Optimize SEO title and meta description. Keep factual; do not invent stats. Scenario A UMBFY digital services voice when business context is included.",
      includeBusinessContext,
      excludedKnowledgeSourceIds: includeBusinessContext && ids.manualKnowledgeBId ? [ids.manualKnowledgeBId] : [],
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
    const submitted = await api("POST", "/umbraco/management/api/v1/umbfy/content-studio/ai/jobs", submitBody);
    if (submitted.status !== 201 && submitted.status !== 200) {
      record(label, "FAIL", { note: `submit status=${submitted.status} ${submitted.text?.slice?.(0, 400)}` });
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
    record(job?.state === "Completed" ? label : label, job?.state === "Completed" ? "PASS" : "FAIL", {
      note: `jobId=${jobId} state=${job?.state} proposalId=${job?.proposalId} failure=${job?.failureKind || ""}`,
    });
    return job;
  }

  const jobB = await runSeoJob("generation-b-generic", false);
  const jobC = await runSeoJob("generation-c-business-aware", true);
  if (jobB?.proposalId) ids.proposalBId = jobB.proposalId;
  if (jobC?.proposalId) ids.proposalCId = jobC.proposalId;
  await shot("m396-generation-complete");

  // Cross-site isolation check: Scenario B profile must not be returned for Scenario A site when assigned to A
  const bySiteCheck = await api(
    "GET",
    `/umbraco/management/api/v1/umbfy/content-studio/business-profiles/by-site/${SITE_ROOT}`,
  );
  const assignedId = bySiteCheck.json?.id;
  record(
    "cross-site-profile-isolation",
    assignedId === ids.profileAId ? "PASS" : "FAIL",
    { note: `by-site profile=${assignedId} expectedA=${ids.profileAId}` },
  );

  // Security: restricted editor / SQL / multi-node remain documented as Not Run when unavailable
  record("restricted-editor-runtime", "NOT RUN", {
    note: "Create editor@local.test without Content Studio manage permissions; exercise deny paths (owner kit).",
  });
  record("sql-server-runtime", "BLOCKED", { note: "Docker SQL permission denied on this agent VM" });
  record("multi-node-runtime", "NOT RUN", { note: "Requires shared SQL + DP keys harness on owner machine" });
  record("real-openai-execution", "NOT RUN", {
    note: "No OPENAI_API_KEY / owner consent in this agent environment",
  });

  const failed = steps.some((s) => s.status === "FAIL");
  await finish(failed ? 1 : 0);
}

main().catch(async (err) => {
  console.error(err);
  fs.writeFileSync(
    RESULT_PATH,
    JSON.stringify({ error: String(err?.message || err), steps, realOpenAi: "NOT RUN" }, null, 2),
  );
  process.exit(1);
});
