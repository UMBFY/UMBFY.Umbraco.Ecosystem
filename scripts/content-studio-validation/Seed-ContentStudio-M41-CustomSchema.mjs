import { createRequire } from "module";
import { randomUUID } from "crypto";
import fs from "fs";
const require = createRequire(process.env.PLAYWRIGHT_MODULES || "/agent/repos/UMBFY.Umbraco.Ecosystem/tests/ci/ui/node_modules");
const { chromium } = require("playwright");
const BO = process.env.UMBFY_CI_BASE_URL || "https://127.0.0.1:44372";
const user = process.env.UMBFY_CI_ADMIN_EMAIL || "admin@local.test";
const password = process.env.UMBFY_CI_ADMIN_PASSWORD || "Env02_Val!dation_P@ss1";
const browser = await chromium.launch(process.env.PLAYWRIGHT_CHROMIUM ? { executablePath: process.env.PLAYWRIGHT_CHROMIUM } : {});
const ctx = await browser.newContext({ ignoreHTTPSErrors: true });
const page = await ctx.newPage();
let token = null;
page.on("request", (r) => {
  const a = r.headers()["authorization"];
  if (a?.startsWith("Bearer ")) token = a;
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

await page.goto(BO + "/umbraco", { waitUntil: "networkidle", timeout: 180000 });
const userInput = page
  .locator("#username-input, input[name='username'], uui-input[name='username'] input, input[type='email']")
  .first();
const loginVisible = await userInput.isVisible({ timeout: 30000 }).catch(() => false);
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
    await page.goto(BO + "/umbraco/section/content", { waitUntil: "domcontentloaded", timeout: 60000 }).catch(() => {});
  }
  await page.waitForTimeout(500);
}
if (!token) {
  console.error("NO TOKEN for", user);
  process.exit(1);
}
await page.goto(BO + "/umbraco/section/content", { waitUntil: "domcontentloaded", timeout: 60000 }).catch(() => {});

async function api(method, path, body) {
  return page.evaluate(async ({ method, path, body, token }) => {
    const r = await fetch(path, {
      method,
      headers: { Authorization: token, "Content-Type": "application/json", Accept: "application/json" },
      body: body === undefined ? undefined : JSON.stringify(body),
    });
    const text = await r.text();
    let json = null;
    try { json = text ? JSON.parse(text) : null; } catch { json = { raw: text }; }
    return {
      status: r.status,
      json,
      text: text.slice(0, 4000),
      headers: Object.fromEntries([...r.headers.entries()].filter(([k]) => /location|umb|error/i.test(k))),
    };
  }, { method, path, body, token });
}

async function findDocumentTypeByAlias(alias) {
  // Prefer Component Intelligence catalogue (always available for admins).
  const cat = await api("GET", "/umbraco/management/api/v1/umbfy/content-studio/component-intelligence");
  const hit = [...(cat.json?.documentTypes || []), ...(cat.json?.elementTypes || [])].find((d) => d.alias === alias);
  if (!hit?.key) return null;
  const full = await api("GET", `/umbraco/management/api/v1/document-type/${hit.key}`);
  return full.status === 200 ? full.json : null;
}

async function findDataTypeByName(name) {
  const filter = await api("GET", "/umbraco/management/api/v1/filter/data-type?skip=0&take=200");
  const items = filter.json?.items || [];
  return items.find((d) => d.name === name) || null;
}

const ids = {
  tile: randomUUID(),
  banner: randomUUID(),
  container: randomUUID(),
  settings: randomUUID(),
  hardSettings: randomUUID(),
  textboxDt: null,
  unsupportedDt: null,
  gridA: randomUUID(),
  gridB: randomUUID(),
  page: randomUUID(),
  areaOpen: randomUUID(),
  areaRestricted: randomUUID(),
};

const filter = await api("GET", "/umbraco/management/api/v1/filter/data-type?skip=0&take=200");
console.log("filter data-type", filter.status, "count", (filter.json?.items || []).length);
const allDt = filter.json?.items || [];
const textbox = allDt.find((d) => /textbox|text box/i.test(d.name) && !/area/i.test(d.name)) || allDt.find((d) => d.name === "Textstring");
const plainJson = allDt.find((d) => /plain\.json|json/i.test(d.name) || /header design|footer design/i.test(d.name));
console.log("textbox", textbox?.id, textbox?.name, "plain", plainJson?.id, plainJson?.name);
ids.textboxDt = textbox?.id;
ids.unsupportedDt = plainJson?.id;
if (!ids.textboxDt || !ids.unsupportedDt) {
  console.error("Missing base data types");
  process.exit(1);
}

function prop(alias, name, dataTypeId, mandatory = false) {
  return {
    id: randomUUID(),
    container: null,
    sortOrder: 0,
    alias,
    name,
    description: null,
    dataType: { id: dataTypeId },
    variesByCulture: false,
    variesBySegment: false,
    validation: { mandatory, mandatoryMessage: null, regEx: null, regExMessage: null },
    appearance: { labelOnTop: false },
  };
}

async function ensureElement(alias, name, properties, preferredId) {
  const existing = await findDocumentTypeByAlias(alias);
  if (existing?.id) {
    console.log("reuse element", alias, existing.id);
    return existing.id;
  }
  const id = preferredId;
  const body = {
    id,
    alias,
    name,
    description: "M4.1 custom schema fixture",
    icon: "icon-brick",
    allowedAsRoot: false,
    variesByCulture: false,
    variesBySegment: false,
    isElement: true,
    parent: null,
    folders: [],
    compositions: [],
    allowedTemplates: [],
    defaultTemplate: null,
    cleanup: { preventCleanup: false, keepAllVersionsNewerThanDays: null, keepLatestVersionCount: null },
    collection: null,
    historyCleanup: null,
    properties,
    containers: properties.length ? [{ id: randomUUID(), parent: null, name: "Content", type: "Group", sortOrder: 0 }] : [],
  };
  if (body.containers.length) {
    const cid = body.containers[0].id;
    for (const p of body.properties) p.container = { id: cid };
  }
  const res = await api("POST", "/umbraco/management/api/v1/document-type", body);
  console.log("create element", alias, res.status, res.headers.location || "", res.text.slice(0, 400));
  if (res.status >= 400) process.exit(1);
  return id;
}

ids.settings = await ensureElement("acmeCiSettings", "ACME CI Settings", [prop("themeColor", "Theme color", ids.textboxDt, true)], ids.settings);
ids.hardSettings = await ensureElement(
  "acmeCiHardSettings",
  "ACME CI Hard Settings",
  [prop("legacyWidget", "Legacy widget", ids.unsupportedDt, true)],
  ids.hardSettings,
);
ids.tile = await ensureElement("acmeCiTile", "ACME CI Tile", [prop("heading", "Heading", ids.textboxDt, true)], ids.tile);
ids.banner = await ensureElement("acmeCiBanner", "ACME CI Banner", [
  prop("headline", "Headline", ids.textboxDt, true),
  prop("legacyWidget", "Legacy widget", ids.unsupportedDt, true),
], ids.banner);
ids.container = await ensureElement("acmeCiContainer", "ACME CI Container", [prop("title", "Title", ids.textboxDt, false)], ids.container);

function blockGridValues(blocks, gridColumns = 12, min = 0, max = null) {
  return [
    { alias: "blocks", value: blocks },
    { alias: "gridColumns", value: gridColumns },
    { alias: "validationLimit", value: { min, max } },
  ];
}

const containerAreas = [
  {
    key: ids.areaOpen,
    alias: "openSlot",
    columnSpan: 6,
    rowSpan: 1,
    minAllowed: 0,
    maxAllowed: null,
    createLabel: "Open",
    specifiedAllowance: [],
  },
  {
    key: ids.areaRestricted,
    alias: "tileOnly",
    columnSpan: 6,
    rowSpan: 1,
    minAllowed: 0,
    maxAllowed: 2,
    createLabel: "Tiles",
    specifiedAllowance: [{ elementTypeKey: ids.tile, minAllowed: 0, maxAllowed: 2 }],
  },
];

const gridABlocks = [
  {
    contentElementTypeKey: ids.container,
    settingsElementTypeKey: ids.settings,
    label: "Container",
    allowAtRoot: true,
    allowInAreas: false,
    columnSpanOptions: [{ columnSpan: 12 }],
    rowMinSpan: 1,
    rowMaxSpan: 1,
    areaGridColumns: 12,
    areas: containerAreas,
  },
  {
    contentElementTypeKey: ids.tile,
    label: "Tile",
    allowAtRoot: false,
    allowInAreas: true,
    columnSpanOptions: [{ columnSpan: 6 }],
    rowMinSpan: 1,
    rowMaxSpan: 1,
    areas: [],
  },
  {
    contentElementTypeKey: ids.banner,
    label: "Banner",
    allowAtRoot: true,
    allowInAreas: false,
    columnSpanOptions: [{ columnSpan: 12 }],
    rowMinSpan: 1,
    rowMaxSpan: 1,
    areas: [],
  },
];

const gridBBlocks = [
  {
    contentElementTypeKey: ids.banner,
    label: "Banner only",
    allowAtRoot: true,
    allowInAreas: false,
    columnSpanOptions: [{ columnSpan: 12 }],
    rowMinSpan: 1,
    rowMaxSpan: 1,
    areas: [],
  },
  {
    contentElementTypeKey: ids.tile,
    settingsElementTypeKey: ids.hardSettings,
    label: "Tile root",
    allowAtRoot: true,
    allowInAreas: false,
    columnSpanOptions: [{ columnSpan: 12 }],
    rowMinSpan: 1,
    rowMaxSpan: 1,
    areas: [],
  },
];

async function ensureDataType(preferredId, name, values) {
  const existing = await findDataTypeByName(name);
  if (existing?.id) {
    const full = await api("GET", `/umbraco/management/api/v1/data-type/${existing.id}`);
    const put = await api("PUT", `/umbraco/management/api/v1/data-type/${existing.id}`, {
      ...full.json,
      name,
      editorAlias: "Umbraco.BlockGrid",
      editorUiAlias: "Umb.PropertyEditorUi.BlockGrid",
      values,
    });
    console.log("update DT", name, existing.id, put.status, put.text.slice(0, 300));
    if (put.status >= 400) process.exit(1);
    return existing.id;
  }
  const body = {
    id: preferredId,
    name,
    editorAlias: "Umbraco.BlockGrid",
    editorUiAlias: "Umb.PropertyEditorUi.BlockGrid",
    values,
  };
  const res = await api("POST", "/umbraco/management/api/v1/data-type", body);
  console.log("create DT", name, res.status, res.headers.location || "", res.text.slice(0, 500));
  if (res.status >= 400) process.exit(1);
  return preferredId;
}

ids.gridA = await ensureDataType(ids.gridA, "ACME CI Main Grid", blockGridValues(gridABlocks));
ids.gridB = await ensureDataType(ids.gridB, "ACME CI Promo Grid", blockGridValues(gridBBlocks));

const existingPage = await findDocumentTypeByAlias("acmeCiLanding");
if (existingPage?.id) {
  ids.page = existingPage.id;
  const pageContainerId = existingPage.containers?.[0]?.id || randomUUID();
  const putPage = await api("PUT", `/umbraco/management/api/v1/document-type/${existingPage.id}`, {
    ...existingPage,
    containers: existingPage.containers?.length
      ? existingPage.containers
      : [{ id: pageContainerId, parent: null, name: "Content", type: "Group", sortOrder: 0 }],
    properties: [
      { ...prop("mainGrid", "Main grid", ids.gridA, false), container: { id: pageContainerId }, sortOrder: 0, id: existingPage.properties?.find((p) => p.alias === "mainGrid")?.id || randomUUID() },
      { ...prop("promoGrid", "Promo grid", ids.gridB, false), container: { id: pageContainerId }, sortOrder: 1, id: existingPage.properties?.find((p) => p.alias === "promoGrid")?.id || randomUUID() },
      { ...prop("legacyCode", "Legacy code", ids.unsupportedDt, true), container: { id: pageContainerId }, sortOrder: 2, id: existingPage.properties?.find((p) => p.alias === "legacyCode")?.id || randomUUID() },
    ],
  });
  console.log("update page acmeCiLanding", putPage.status, putPage.text.slice(0, 400));
  if (putPage.status >= 400) process.exit(1);
} else {
  const pageContainerId = randomUUID();
  const pageBody = {
    id: ids.page,
    alias: "acmeCiLanding",
    name: "ACME CI Landing",
    description: "M4.1 unrelated custom schema fixture",
    icon: "icon-document",
    allowedAsRoot: true,
    variesByCulture: false,
    variesBySegment: false,
    isElement: false,
    parent: null,
    folders: [],
    compositions: [],
    allowedTemplates: [],
    defaultTemplate: null,
    cleanup: { preventCleanup: false, keepAllVersionsNewerThanDays: null, keepLatestVersionCount: null },
    collection: null,
    allowedDocumentTypes: [],
    containers: [{ id: pageContainerId, parent: null, name: "Content", type: "Group", sortOrder: 0 }],
    properties: [
      { ...prop("mainGrid", "Main grid", ids.gridA, false), container: { id: pageContainerId }, sortOrder: 0 },
      { ...prop("promoGrid", "Promo grid", ids.gridB, false), container: { id: pageContainerId }, sortOrder: 1 },
      { ...prop("legacyCode", "Legacy code", ids.unsupportedDt, true), container: { id: pageContainerId }, sortOrder: 2 },
    ],
  };
  const pageRes = await api("POST", "/umbraco/management/api/v1/document-type", pageBody);
  console.log("create page", pageRes.status, pageRes.headers.location || "", pageRes.text.slice(0, 600));
  if (pageRes.status >= 400) process.exit(1);
}

const cat = await api("GET", "/umbraco/management/api/v1/umbfy/content-studio/component-intelligence");
const aliases = [...(cat.json?.documentTypes || []), ...(cat.json?.elementTypes || [])].map((x) => x.alias);
const landing = (cat.json?.documentTypes || []).find((d) => d.alias === "acmeCiLanding");
const grids = (landing?.properties || []).filter((p) => /blockgrid/i.test(`${p.propertyEditorAlias || ""} ${p.kind || ""}`));
const hit = {
  ids,
  catalogueStatus: cat.status,
  fingerprint: cat.json?.schemaFingerprint,
  hasLanding: aliases.includes("acmeCiLanding"),
  hasTile: aliases.includes("acmeCiTile"),
  hasBanner: aliases.includes("acmeCiBanner"),
  hasContainer: aliases.includes("acmeCiContainer"),
  gridAliases: grids.map((g) => g.alias),
  gridDataTypeKeys: grids.map((g) => g.dataTypeKey),
};
fs.writeFileSync("/tmp/m41-custom-schema-seed.json", JSON.stringify(hit, null, 2));
console.log(JSON.stringify(hit, null, 2));
await browser.close();
