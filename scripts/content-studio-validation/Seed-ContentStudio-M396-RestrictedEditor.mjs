#!/usr/bin/env node
/**
 * Seeds a restricted backoffice editor on the local Content Studio pilot host.
 * - Content section only (no Settings → no BI manage / discovery run)
 * - Document start node = Scenario B site only
 * - Language limited to en-US
 *
 * Safety: refuses non-loopback hosts and production-looking URLs.
 * Does not print passwords.
 *
 * Env:
 *   QA_BACKOFFICE (default https://127.0.0.1:44372)
 *   QA_PASSWORD / UMBFY_CI_ADMIN_PASSWORD
 *   CS_PILOT_SITE_ROOT_B (required — Scenario B home key)
 *   CS_M396_EDITOR_USER (default editor@local.test)
 *   CS_M396_EDITOR_PASSWORD (default Editor_Val!dation_P@ss1)
 */
import { createRequire } from "module";
import path from "path";
import { fileURLToPath } from "url";

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const REPO = path.resolve(__dirname, "../..");
const require = createRequire(
  process.env.PLAYWRIGHT_MODULES || path.join(REPO, "tests/ci/ui/node_modules"),
);
const { chromium } = require("playwright");

const BO = (process.env.QA_BACKOFFICE || "https://127.0.0.1:44372").replace(/\/$/, "");
const adminUser = process.env.QA_USER || "admin@local.test";
const adminPassword =
  process.env.QA_PASSWORD ||
  process.env.UMBFY_CI_ADMIN_PASSWORD ||
  process.env.Umbraco__CMS__Unattended__UnattendedUserPassword ||
  "Env02_Val!dation_P@ss1";
const SITE_B = process.env.CS_PILOT_SITE_ROOT_B || "";
const editorEmail = process.env.CS_M396_EDITOR_USER || "editor@local.test";
const editorPassword = process.env.CS_M396_EDITOR_PASSWORD || "Editor_Val!dation_P@ss1";
const GROUP_ALIAS = "m396RestrictedEditors";

function assertPilotHost(url) {
  let u;
  try {
    u = new URL(url);
  } catch {
    throw new Error(`Invalid QA_BACKOFFICE: ${url}`);
  }
  const host = u.hostname.toLowerCase();
  const allowed =
    host === "127.0.0.1" ||
    host === "localhost" ||
    host === "::1" ||
    host.endsWith(".local") ||
    host.endsWith(".test");
  if (!allowed) {
    throw new Error(
      `Refusing to seed restricted editor against non-pilot host '${host}'. Use loopback / .local / .test only.`,
    );
  }
  if (/prod|production|live|customer/i.test(host + u.pathname)) {
    throw new Error(`Refusing host that looks like production: ${url}`);
  }
}

assertPilotHost(BO);
if (!SITE_B) {
  console.error("CS_PILOT_SITE_ROOT_B is required (Scenario B website root key).");
  process.exit(1);
}

const browser = await chromium.launch(process.env.CHROMIUM ? { executablePath: process.env.CHROMIUM } : {});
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

await page.goto(BO + "/umbraco", { waitUntil: "networkidle", timeout: 180_000 });
const userInput = page.locator("#username-input, input[type='email']").first();
if (await userInput.isVisible({ timeout: 30_000 }).catch(() => false)) {
  await userInput.fill(adminUser);
  await page.locator("#password-input, input[type='password']").first().fill(adminPassword);
  await page.getByRole("button", { name: /login/i }).click().catch(async () => {
    await page.locator('button[type="submit"]').first().click();
  });
}
for (let i = 0; i < 60 && !token; i++) {
  if (i === 5) await page.goto(BO + "/umbraco/section/content", { waitUntil: "domcontentloaded" }).catch(() => {});
  await page.waitForTimeout(1000);
}
if (!token) {
  console.error("Admin login failed (no bearer).");
  process.exit(1);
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
        json = null;
      }
      return {
        status: r.status,
        json,
        text: text?.slice?.(0, 1500),
        resource: r.headers.get("umb-generated-resource"),
      };
    },
    { method, apiPath, body, token },
  );
}

const editorGroup = await api("GET", "/umbraco/management/api/v1/user-group/44dc260e-b4d4-4dd9-9081-eec5598f1641");
const fallbackPermissions = editorGroup.json?.fallbackPermissions || [];

const groups = await api("GET", "/umbraco/management/api/v1/user-group?skip=0&take=50");
let groupId = (groups.json?.items || []).find((g) => g.alias === GROUP_ALIAS)?.id;
if (!groupId) {
  const created = await api("POST", "/umbraco/management/api/v1/user-group", {
    name: "M396 Restricted Editors",
    alias: GROUP_ALIAS,
    documentRootAccess: false,
    documentStartNode: { id: SITE_B },
    mediaRootAccess: false,
    mediaStartNode: null,
    elementRootAccess: false,
    elementStartNode: null,
    sections: ["Umb.Section.Content"],
    languages: ["en-US"],
    hasAccessToAllLanguages: false,
    fallbackPermissions,
    permissions: [],
  });
  if (created.status !== 201 && created.status !== 200) {
    console.error("Create group failed", created.status, created.text);
    process.exit(1);
  }
  groupId = created.resource;
  console.log("Created group", groupId);
} else {
  const put = await api("PUT", `/umbraco/management/api/v1/user-group/${groupId}`, {
    name: "M396 Restricted Editors",
    alias: GROUP_ALIAS,
    icon: "icon-users",
    documentRootAccess: false,
    documentStartNode: { id: SITE_B },
    mediaRootAccess: false,
    mediaStartNode: null,
    elementRootAccess: false,
    elementStartNode: null,
    sections: ["Umb.Section.Content"],
    languages: ["en-US"],
    hasAccessToAllLanguages: false,
    fallbackPermissions,
    permissions: [],
  });
  if (put.status !== 200) {
    console.error("Update group failed", put.status, put.text);
    process.exit(1);
  }
  console.log("Updated group", groupId);
}

const users = await api("GET", "/umbraco/management/api/v1/user?skip=0&take=100");
let userId = (users.json?.items || []).find((u) => u.email === editorEmail)?.id;
if (!userId) {
  const createdUser = await api("POST", "/umbraco/management/api/v1/user", {
    email: editorEmail,
    userName: editorEmail,
    name: "Restricted Editor",
    userGroupIds: [{ id: groupId }],
  });
  if (createdUser.status !== 201 && createdUser.status !== 200) {
    console.error("Create user failed", createdUser.status, createdUser.text);
    process.exit(1);
  }
  userId = createdUser.resource;
  console.log("Created user", userId);
} else {
  console.log("Reusing user", userId);
}

const pwd = await api("POST", `/umbraco/management/api/v1/user/${userId}/change-password`, {
  newPassword: editorPassword,
});
if (pwd.status !== 200 && pwd.status !== 204) {
  console.error("Set password failed", pwd.status, pwd.text);
  process.exit(1);
}

console.log("Restricted editor ready:", editorEmail);
console.log("Group start node:", SITE_B);
console.log("Export: CS_M396_EDITOR_USER / CS_M396_EDITOR_PASSWORD (password not printed)");
await browser.close();
