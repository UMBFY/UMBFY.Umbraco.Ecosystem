import { readFile } from "node:fs/promises";
import { test, expect, type Page, type Locator } from "@playwright/test";
import { login, openDocument, readRememberedBearer } from "../helpers/backoffice.js";
import { capture, readSeed, type SeedManifest } from "../helpers/evidence.js";

const formsPath = "/umbraco/management/api/v1/umbfy/inqivo/forms";
const inboxPath = "/umbraco/management/api/v1/umbfy/inqivo/submissions";
const analyticsPath = "/umbraco/management/api/v1/umbfy/inqivo/analytics";
const analyticsViewPath = "/umbraco/section/umbfy/inqivo/view/analytics";
function analyticsQuery() { const now = Date.now(); return `?from=${new Date(now - 6 * 86400000).toISOString().slice(0, 10)}&before=${new Date(now + 86400000).toISOString().slice(0, 10)}`; }
const foreignRoot = "c1d1a002-0000-4000-8000-000000000010";
const formsViewPath = "/umbraco/section/umbfy/inqivo/view/forms";
const statusPath = "/umbraco/management/api/v1/umbfy/inqivo/status";
const hubPath = "/umbraco/section/umbfy";
const overviewPath = hubPath + "/inqivo/view/overview";
const legacyOverviewPath = "/umbraco/section/inqivo/view/overview";
const packageId = "UMBFY.Umbraco.Inqivo";

// At desktop width, the main view must span the shell rather than shrink to its contents.
async function expectFullWidth(page: Page, view: Locator) {
  const width = page.viewportSize()!.width;
  try {
    await expect.poll(async () => Math.round((await view.boundingBox())?.width ?? 0), { timeout: 5_000 }).toBeGreaterThanOrEqual(width - 360);
    await expect.poll(async () => {
      const box = await view.boundingBox();
      return box ? Math.round(box.x + box.width) : 0;
    }, { timeout: 5_000 }).toBeGreaterThanOrEqual(width - 32);
  } catch (error) {
    // Geometry only; no page contents, identities or tokens.
    const layout = await view.evaluate(node => {
      const chain: Array<{ tag: string; width: number; left: number; display: string; flex: string; cssWidth: string }> = [];
      let element: Element | null = node;
      while (element) {
        const box = element.getBoundingClientRect(), style = getComputedStyle(element);
        chain.push({ tag: element.tagName, width: Math.round(box.width), left: Math.round(box.x), display: style.display, flex: style.flex, cssWidth: style.width });
        const parent = element.parentElement;
        const root = element.getRootNode();
        element = element.assignedSlot ?? parent ?? (root instanceof ShadowRoot ? root.host : null);
      }
      return chain;
    });
    console.log("Full-width layout chain:", JSON.stringify(layout));
    throw error;
  }
}

function scenarioEditor(seed: SeedManifest, scenario: "allowed" | "denied" | "formsOnly" | "readOnly" | "exportOnly" | "administrator") {
  const editor = seed.inqivoEditors?.[scenario];
  const password = process.env.UMBFY_CI_INQIVO_EDITOR_PASSWORD;
  if (!editor?.email || !editor.key || !password)
    throw new Error("Missing disposable Inqivo editor fixture: " + scenario);
  return { email: editor.email, password };
}

// Use the same authenticated browser session as the real UI. Only return the status and non-secret metadata.
async function readStatus(page: Page) {
  const token = readRememberedBearer(page);
  if (!token) throw new Error("No backoffice access token handle captured.");
  return page.evaluate(async ({ path, token }) => {
    const response = await fetch(path, {
      headers: { Authorization: "Bearer " + token, Accept: "application/json" },
      credentials: "include",
      cache: "no-store",
    });
    return {
      status: response.status,
      cacheControl: response.headers.get("cache-control"),
      body: response.ok ? await response.json() as unknown : null,
    };
  }, { path: statusPath, token });
}

test("Inqivo is published and anonymous status requests are rejected", async ({ request }) => {
  const seed = await readSeed();
  expect(seed.hostKind).toBe("validation-host-project-reference");
  expect(seed.umbracoChannel).toBe(process.env.UMBFY_CI_UMBRACO_CHANNEL);
  expect(Object.keys(seed.inqivoEditors ?? {}).sort()).toEqual(["administrator", "allowed", "denied", "exportOnly", "formsOnly", "readOnly"]);
  const version = seed.packages.find(p => p.id === packageId)?.version.split("+")[0];
  expect(version).toBe("0.1.0-alpha.1");
  const manifest = await request.get("/App_Plugins/UMBFY.Inqivo/umbraco-package.json");
  expect(manifest.status()).toBe(200);
  expect(await manifest.json()).toMatchObject({ id: packageId, version });
  expect((await request.get("/App_Plugins/UMBFY.Inqivo/umbfy-inqivo.js")).status()).toBe(200);
  expect((await request.get(inboxPath + "/sites", { maxRedirects: 0 })).status()).toBe(401);
  expect((await request.get(analyticsPath + "/sites", { maxRedirects: 0 })).status()).toBe(401);
  expect((await request.get(inboxPath + "/" + seed.homeKey + "/export?formId=00000000-0000-0000-0000-000000000001", { maxRedirects: 0 })).status()).toBe(401);
  expect((await request.post(inboxPath + "/" + seed.homeKey + "/00000000-0000-0000-0000-000000000001/erase", {
    data: { formId: "00000000-0000-0000-0000-000000000001", confirmed: true }, maxRedirects: 0,
  })).status()).toBe(401);
  const anonymous = await request.get(statusPath, { maxRedirects: 0 });
  expect(anonymous.status(), "anonymous requests must not read package metadata").toBe(401);
  expect((await request.get(formsPath + "/sites", { maxRedirects: 0 })).status()).toBe(401);
  expect((await request.post(formsPath + "/" + seed.homeKey, { data: { displayName: "Anonymous", templateKey: "blank" }, maxRedirects: 0 })).status()).toBe(401);
});

// Keep this route inventory aligned with the controller-level guard in InqivoEndpointSecurityTests.
test("every Inqivo management action rejects an anonymous request before executing", async ({ request }) => {
  const seed = await readSeed();
  const root = seed.homeKey;
  const id = "00000000-0000-4000-8000-000000000001";
  const routes = [
    ["GET", `status`],
    ["GET", `analytics/sites`],
    ["GET", `analytics/${root}${analyticsQuery()}`],
    ["POST", `form-picker/search`],
    ["POST", `form-picker/resolve`],
    ["GET", `forms/sites`],
    ["GET", `forms/${root}`],
    ["POST", `forms/${root}`],
    ["GET", `forms/${root}/${id}`],
    ["PUT", `forms/${root}/${id}`],
    ["POST", `forms/${root}/${id}/publish`],
    ["POST", `forms/${root}/${id}/archive`],
    ["GET", `forms/${root}/${id}/versions`],
    ["GET", `forms/${root}/${id}/versions/1`],
    ["GET", `leads/sites`],
    ["GET", `leads/${root}/access`],
    ["POST", `leads/${root}/contacts/search`],
    ["POST", `leads/${root}/opportunities/search`],
    ["GET", `leads/${root}/contacts/${id}`],
    ["GET", `leads/${root}/opportunities/${id}`],
    ["POST", `leads/${root}/contacts`],
    ["POST", `leads/${root}/contacts/${id}/update`],
    ["POST", `leads/${root}/opportunities`],
    ["POST", `leads/${root}/opportunities/${id}/update`],
    ["GET", `leads/${root}/opportunities/${id}/activity`],
    ["GET", `leads/${root}/opportunities/${id}/submissions`],
    ["POST", `leads/${root}/opportunities/${id}/link`],
    ["POST", `leads/${root}/opportunities/${id}/unlink`],
    ["POST", `leads/${root}/contacts/${id}/erase`],
    ["POST", `leads/${root}/opportunities/${id}/erase`],
    ["POST", `leads/${root}/assignees/search`],
    ["GET", `leads/${root}/opportunities/${id}/work`],
    ["POST", `leads/${root}/opportunities/${id}/assignment`],
    ["POST", `leads/${root}/opportunities/${id}/follow-up`],
    ["GET", `leads/${root}/opportunities/${id}/notes`],
    ["POST", `leads/${root}/opportunities/${id}/notes`],
    ["POST", `leads/${root}/opportunities/${id}/notes/${id}/erase`],
    ["GET", `leads/${root}/erasure-history`],
    ["POST", `leads/${root}/privacy/lookup`],
    ["GET", `submissions/sites`],
    ["GET", `submissions/${root}`],
    ["GET", `submissions/${root}/${id}`],
    ["GET", `submissions/${root}/export-access`],
    ["GET", `submissions/${root}/export?formId=${id}`],
    ["GET", `submissions/${root}/delete-access`],
    ["POST", `submissions/${root}/${id}/erase`],
    ["GET", `submissions/${root}/deletion-history`],
    ["GET", `workflows/${root}/${id}/executions`],
    ["GET", `workflows/${root}/${id}/executions/${id}`],
    ["GET", `workflows/${root}/${id}`],
    ["POST", `workflows/${root}/${id}/publish`],
  ] as const;
  const prefix = "/umbraco/management/api/v1/umbfy/inqivo/";
  // Bound concurrency to keep the disposable host responsive, and log only the route/method on failure.
  for (let i = 0; i < routes.length; i += 5) {
    await Promise.all(routes.slice(i, i + 5).map(async ([method, path]) => {
      const response = await request.fetch(prefix + path, {
        method, maxRedirects: 0, ...(method === "GET" ? {} : { data: {} }),
      });
      expect(response.status(), `${method} ${path} must require backoffice authentication`).toBe(401);
      await response.dispose();
    }));
  }
});

test("permitted editor can open and refresh the real Inqivo Overview", async ({ page }, testInfo) => {
  const seed = await readSeed();
  const version = seed.packages.find(p => p.id === packageId)?.version.split("+")[0];
  expect(version).toBeTruthy();
  await login(page, scenarioEditor(seed, "allowed"));
  const status = await readStatus(page);
  expect(status.status).toBe(200);
  expect(status.cacheControl).toContain("no-store");
  expect(status.body).toEqual({ packageId, name: "Inqivo", version, state: "foundation" });

  await page.goto(hubPath);
  const nav = page.getByTestId("umbfy-navigation");
  const group = nav.locator('[data-group="umbfyInqivo"]');
  await expect(group).toBeVisible();
  const link = group.getByRole("link", { name: "Overview", exact: true });
  await expect(link).toHaveAttribute("href", overviewPath);
  await link.click();
  const overview = page.getByTestId("inqivo-overview");
  await expect(overview.getByTestId("inqivo-status")).toBeVisible();
  await expect(overview.getByTestId("inqivo-status")).toContainText(version!);
  await expect(overview.getByText("Foundation preview", { exact: true })).toBeVisible();
  await expect(link).toHaveAttribute("aria-current", "page");
  await expectFullWidth(page, overview);
  await capture(page, testInfo, "overview");

  const refreshed = page.waitForResponse(r => new URL(r.url()).pathname === statusPath && r.request().method() === "GET");
  await overview.locator('uui-button[label="Refresh package status"]').click();
  expect((await refreshed).status()).toBe(200);
  await expect(overview.getByTestId("inqivo-status")).toBeVisible();

  // The native section address must remain usable when the installed Hub moves it into the shared shell.
  await page.goto(legacyOverviewPath);
  await expect(page).toHaveURL(new RegExp(overviewPath + "$"));
  await expect(page.getByTestId("inqivo-status")).toContainText(version!);
  await page.reload();
  await expect(page.getByTestId("inqivo-status")).toContainText(version!);
  await capture(page, testInfo, "overview-deep-link");
});

test("Hub access alone cannot open Inqivo or read its management endpoint", async ({ page }, testInfo) => {
  const seed = await readSeed();
  expect(seed.inqivoEditors?.allowed?.key).not.toBe(seed.inqivoEditors?.denied?.key);
  await login(page, scenarioEditor(seed, "denied"));
  const denied = await readStatus(page);
  expect(denied.status).toBe(403);
  expect(denied.body).toBeNull();
  expect((await management(page, '/sites')).status).toBe(403);
  expect((await management(page, '/sites', 'GET', undefined, inboxPath)).status).toBe(403);
  expect((await management(page, '/' + seed.homeKey)).status).toBe(403);
  expect((await management(page, '/' + seed.homeKey, 'POST', { displayName: 'Denied', templateKey: 'blank' })).status).toBe(403);

  await page.goto(hubPath);
  const nav = page.getByTestId("umbfy-navigation");
  await expect(nav).toBeVisible();
  await expect(nav.locator('a[href^="/umbraco/section/umbfy/view/"]').first()).toBeVisible();
  await expect(nav.locator('[data-group="umbfyInqivo"]')).toHaveCount(0);
  await page.goto(overviewPath);
  // Force the hosted route without using navigation. Hub fallback must not instantiate an authorized Overview.
  await expect(page.getByTestId("umbfy-navigation")).toBeVisible();
  await expect(page.getByTestId("inqivo-status")).toHaveCount(0);
  await expect(page.locator("umbfy-inqivo-overview")).toHaveCount(0);
  const stillDenied = await readStatus(page);
  expect(stillDenied.status).toBe(403);
  await capture(page, testInfo, "section-not-granted");
});

interface FormDraft {
  summary: { id: string; siteRootKey: string; revision: number; displayName: string; publishedVersionNumber?: number | null; archivedUtc?: string | null };
  definition: { submitLabel: string; successMessage: string; fields: Array<{ id: string; kind: string; label: string; required: boolean; helpText: string; options: unknown[] }> };
}

async function management<T = unknown>(page: Page, path: string, method = "GET", body?: object, apiPath = formsPath) {
  const token = readRememberedBearer(page);
  if (!token) throw new Error("No backoffice access token handle captured.");
  return page.evaluate(async ({ path, token, method, body }) => {
    const response = await fetch(path, {
      method, headers: { Authorization: "Bearer " + token, Accept: "application/json", ...(body ? { "Content-Type": "application/json" } : {}) },
      credentials: "include", cache: "no-store", body: body ? JSON.stringify(body) : undefined,
    });
    return { status: response.status, cacheControl: response.headers.get("cache-control"), body: response.ok && response.status !== 204 ? await response.json() as T : null };
  }, { path: apiPath + path, token, method, body });
}

test("permitted editor creates scoped drafts and management API preserves immutable versions", async ({ page }, testInfo) => {
  const seed = await readSeed();
  await login(page, scenarioEditor(seed, "allowed"));
  const sites = await management<{ total: number; items: Array<{ key: string; name: string }> }>(page, "/sites");
  expect(sites.status).toBe(200);
  expect(sites.cacheControl).toContain("no-store");
  expect(sites.body).toEqual({ total: 1, items: [{ key: seed.homeKey, name: seed.homeName }] });
  expect((await management(page, "/" + foreignRoot)).status).toBe(403);
  expect((await management(page, "/" + seed.articleKey)).status).toBe(403);
  expect((await management(page, "/" + foreignRoot, "POST", { displayName: "Foreign", templateKey: "blank" })).status).toBe(403);
  const emptyList = await management(page, "/" + seed.homeKey);
  expect(emptyList.status).toBe(200);
  expect(emptyList.body).toEqual({ total: 0, items: [] });
  expect((await management(page, "/" + seed.homeKey + "?page=0")).status).toBe(400);
  expect((await management(page, "/" + seed.homeKey, "POST", { displayName: "Invalid", templateKey: "not-a-template" })).status).toBe(400);

  await page.goto(hubPath);
  const link = page.getByTestId("umbfy-navigation").locator('[data-group="umbfyInqivo"]').getByRole("link", { name: "Forms", exact: true });
  await expect(link).toHaveAttribute("href", formsViewPath);
  const formResponses: Array<{ path: string; status: number }> = [];
  page.on("response", response => {
    const path = new URL(response.url()).pathname;
    if (path.startsWith(formsPath)) formResponses.push({ path, status: response.status() });
  });
  await link.click();
  const forms = page.getByTestId("inqivo-forms");
  try {
    await expect(forms).toBeVisible();
    await expect(forms.getByTestId("inqivo-empty")).toBeVisible();
  } catch (error) {
    // Only collect diagnostic evidence after the disposable editor has authenticated.
    console.log("Forms response statuses:", JSON.stringify(formResponses));
    if (await forms.isVisible()) console.log("Forms visible alert:", await forms.getByRole("alert").allTextContents());
    await capture(page, testInfo, "forms-load-failure");
    throw error;
  }
  await expect(forms.getByTestId("inqivo-site")).toHaveValue(seed.homeKey);
  await expect(link).toHaveAttribute("aria-current", "page");
  await expectFullWidth(page, forms);
  await capture(page, testInfo, "forms-empty");

  await forms.locator('uui-button[label="Create form"]').click();
  await forms.getByLabel("Form name").fill("Contact us");
  await forms.getByLabel("Start with").selectOption("contact");
  await capture(page, testInfo, "create-contact-draft");
  const creation = page.waitForResponse(response => new URL(response.url()).pathname === formsPath + "/" + seed.homeKey && response.request().method() === "POST");
  await forms.getByRole("button", { name: "Create draft" }).click();
  const createdResponse = await creation;
  expect(createdResponse.status()).toBe(201);
  const created = await createdResponse.json() as FormDraft;
  expect(created.summary).toMatchObject({ siteRootKey: seed.homeKey, revision: 1, displayName: "Contact us" });
  expect(created.definition.fields.map(f => f.kind)).toEqual(["shortText", "email", "longText"]);
  await expect(forms.getByTestId("inqivo-forms-table")).toContainText("Contact us");
  await expect(forms.getByTestId("inqivo-forms-table")).toContainText("Draft");
  await expect(page.getByTestId("inqivo-form-navigation").getByRole("link", { name: "Contact us", exact: true })).toBeVisible();

  const base = "/" + seed.homeKey + "/" + created.summary.id;
  expect((await management(page, "/" + foreignRoot + "/" + created.summary.id)).status).toBe(403);
  expect((await management(page, "/" + foreignRoot + "/" + created.summary.id + "/archive", "POST", { expectedRevision: 1 })).status).toBe(403);
  expect((await management(page, "/" + seed.homeKey + "/00000000-0000-0000-0000-000000000001")).status).toBe(404);
  expect((await management(page, base + "/publish", "POST", { expectedRevision: 0 })).status).toBe(400);
  const bad = { ...created.definition, fields: [{ ...created.definition.fields[0], kind: "0" }] };
  expect((await management(page, base, "PUT", { expectedRevision: 1, displayName: "Invalid", definition: bad })).status).toBe(400);
  const published = await management<FormDraft>(page, base + "/publish", "POST", { expectedRevision: 1 });
  expect(published.status).toBe(200);
  expect(published.body?.summary).toMatchObject({ revision: 2, publishedVersionNumber: 1 });
  expect((await management(page, base + "/publish", "POST", { expectedRevision: 1 })).status).toBe(409);
  const renamed = { ...created.definition, fields: created.definition.fields.map((f, index) => index === 0 ? { ...f, label: "Full name" } : f) };
  const saved = await management<FormDraft>(page, base, "PUT", { expectedRevision: 2, displayName: "Contact us", definition: renamed });
  expect(saved.status).toBe(200);
  expect(saved.body?.summary.revision).toBe(3);
  const history = await management<{ total: number; items: Array<{ number: number }> }>(page, base + "/versions");
  expect(history.body).toMatchObject({ total: 1, items: [{ number: 1 }] });
  expect((await management<{ definition: FormDraft["definition"] }>(page, base + "/versions/1")).body?.definition.fields[0].label).toBe("Name");
  expect((await management(page, "/" + foreignRoot + "/" + created.summary.id + "/versions/1")).status).toBe(403);
  const republished = await management<FormDraft>(page, base + "/publish", "POST", { expectedRevision: 3 });
  expect(republished.body?.summary).toMatchObject({ revision: 4, publishedVersionNumber: 2 });
  expect((await management<{ definition: FormDraft["definition"] }>(page, base + "/versions/2")).body?.definition.fields[0].label).toBe("Full name");

  const blank = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Newsletter signup", templateKey: "blank" });
  expect(blank.status).toBe(201);
  const blankPath = "/" + seed.homeKey + "/" + blank.body!.summary.id;
  expect((await management(page, blankPath + "/publish", "POST", { expectedRevision: 1 })).status).toBe(400);
  await forms.locator('uui-button[label="Refresh forms"]').click();
  await expect(forms.getByTestId("inqivo-forms-table").getByRole("row", { name: /Contact us/ })).toContainText("Published");
  await expect(forms.getByTestId("inqivo-forms-table").getByRole("row", { name: /Newsletter signup/ })).toContainText("Draft");
  await expectFullWidth(page, forms);
  await capture(page, testInfo, "forms-list");

  expect((await management(page, base + "/archive", "POST", { expectedRevision: 4 })).status).toBe(200);
  expect((await management(page, base + "/publish", "POST", { expectedRevision: 5 })).status).toBe(409);
  expect((await management(page, base + "/versions/1")).status).toBe(200);
  await page.reload();
  await expect(forms.getByTestId("inqivo-forms-table").getByRole("row", { name: /Contact us/ })).toContainText("Archived");
  await capture(page, testInfo, "forms-archived");
});

test("Form Studio builds, previews, saves and publishes a full-width form", async ({ page }, testInfo) => {
  const seed = await readSeed();
  await login(page, scenarioEditor(seed, "allowed"));
  const created = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Studio demo", templateKey: "blank" });
  expect(created.status).toBe(201);
  const base = "/" + seed.homeKey + "/" + created.body!.summary.id;
  await page.goto(formsViewPath);
  const forms = page.getByTestId("inqivo-forms");
  await forms.getByRole("link", { name: "Edit form Studio demo", exact: true }).click();
  const editor = page.getByTestId("inqivo-form-editor");
  const cards = editor.getByTestId("inqivo-field-card");
  await expect(editor.getByTestId("inqivo-field-canvas")).toBeVisible();
  await expectFullWidth(page, editor);
  await editor.getByRole("button", { name: "Add Short text", exact: true }).click();
  await editor.getByLabel("Field label").fill("Full name");
  await editor.getByLabel("Help text").fill("Your first and last name");
  await editor.getByRole("button", { name: "Add Email", exact: true }).click();
  await editor.getByLabel("Field label").fill("Email address");
  await editor.getByRole("button", { name: "Add Dropdown", exact: true }).dragTo(editor.getByTestId("inqivo-field-drop"));
  await expect(cards).toHaveCount(3);
  await editor.getByLabel("Field label").fill("Enquiry type");
  await editor.getByLabel("Option 1", { exact: true }).fill("Support");
  await editor.locator('uui-button[label="Add option"]').click();
  await editor.getByLabel("Option 2", { exact: true }).fill("Support");
  await editor.locator('uui-button[label="Save draft"]').click();
  await expect(editor.getByRole("alert")).toContainText("use unique option labels");
  await editor.getByLabel("Option 2", { exact: true }).fill("Sales");
  await editor.getByRole("button", { name: "Move field 3 up" }).click();
  await expect(cards.nth(1)).toContainText("Enquiry type");
  await editor.getByRole("button", { name: "Drag field 2" }).dragTo(cards.first());
  await expect(cards.first()).toContainText("Enquiry type");
  await editor.getByRole("button", { name: /Form settings/ }).click();
  await editor.getByLabel("Submit button label").fill("Send enquiry");
  await editor.getByLabel("Success message").fill("Thanks for getting in touch.");
  await cards.first().locator(".field-select").click();
  await capture(page, testInfo, "form-studio-builder");
  await editor.getByRole("button", { name: "Preview", exact: true }).click();
  const preview = editor.getByTestId("inqivo-form-preview");
  await expect(preview.getByTestId("preview-field")).toHaveCount(3);
  await expect(preview.getByRole("button", { name: "Send enquiry" })).toBeDisabled();
  await expect(preview).toContainText("No submissions are collected");
  await capture(page, testInfo, "form-studio-preview");
  await editor.getByRole("button", { name: "Builder", exact: true }).click();
  await editor.getByRole("link", { name: /Back to forms/ }).click();
  const leaveConfirm = page.locator("umb-confirm-modal");
  await expect(leaveConfirm).toContainText("Discard unsaved changes");
  await capture(page, testInfo, "discard-confirmation-popup");
  await leaveConfirm.getByRole("button", { name: "Cancel", exact: true }).click();
  await expect(leaveConfirm).toHaveCount(0);
  await expect(editor).toBeVisible();
  await expect(editor.getByTestId("inqivo-unsaved")).toBeVisible();
  const workspaceTabs = editor.getByTestId("inqivo-form-tabs");
  await expect(workspaceTabs.getByRole("button")).toHaveCount(3);
  await expect(workspaceTabs.getByRole("button", { name: "Workflows", exact: true })).toBeVisible();
  await workspaceTabs.getByRole("button", { name: "Records", exact: true }).click();
  await expect(editor.getByTestId("inqivo-inbox-empty")).toBeVisible();
  await workspaceTabs.getByRole("button", { name: "Form fields", exact: true }).click();
  await expect(cards).toHaveCount(3);
  await expect(editor.getByTestId("inqivo-unsaved")).toBeVisible();
  await cards.first().locator(".field-select").click();
  await editor.locator('uui-button[label="Remove field"]').click();
  const removeConfirm = page.locator("umb-confirm-modal");
  await expect(removeConfirm).toContainText("Remove field?");
  await removeConfirm.getByRole("button", { name: "Cancel", exact: true }).click();
  await expect(removeConfirm).toHaveCount(0);
  await expect(cards).toHaveCount(3);

  const savedResponse = page.waitForResponse(r => new URL(r.url()).pathname === formsPath + base && r.request().method() === "PUT");
  await editor.locator('uui-button[label="Save draft"]').click();
  const saved = await savedResponse;
  expect(saved.status()).toBe(200);
  const savedDraft = await saved.json() as FormDraft;
  expect(savedDraft.summary.revision).toBe(2);
  expect(savedDraft.definition.fields.map(field => field.label)).toEqual(["Enquiry type", "Full name", "Email address"]);
  await expect(editor.getByTestId("inqivo-unsaved")).toHaveCount(0);
  await editor.locator('uui-button[label="Publish"]').click();
  await expect(page.locator("umb-confirm-modal")).toContainText("Publish saved draft");
  await capture(page, testInfo, "publish-confirmation-popup");
  const publishedResponse = page.waitForResponse(r => new URL(r.url()).pathname === formsPath + base + "/publish" && r.request().method() === "POST");
  await page.locator("umb-confirm-modal").getByRole("button", { name: "Publish version", exact: true }).click();
  const published = await publishedResponse;
  expect(published.status()).toBe(200);
  const publishedDraft = await published.json() as FormDraft;
  expect(publishedDraft.summary).toMatchObject({ revision: 3, publishedVersionNumber: 1 });
  await expect(editor).toContainText("Published v1");
  expect((await management<{ definition: FormDraft["definition"] }>(page, base + "/versions/1")).body?.definition).toEqual(savedDraft.definition);
  await capture(page, testInfo, "form-studio-published");

  await cards.first().locator(".field-select").click();
  await editor.getByLabel("Field label").fill("Local category");
  const concurrent = await management<FormDraft>(page, base, "PUT", { expectedRevision: 3, displayName: "Studio demo", definition: { ...publishedDraft.definition, successMessage: "Updated elsewhere" } });
  expect(concurrent.status).toBe(200);
  await editor.locator('uui-button[label="Save draft"]').click();
  await expect(editor.getByRole("alert")).toContainText("This form changed");
  await expect(editor.getByLabel("Field label")).toHaveValue("Local category");
  await capture(page, testInfo, "form-studio-conflict");
  await editor.locator('uui-button[label="Reload latest draft"]').click();
  await page.locator("umb-confirm-modal").getByRole("button", { name: "Discard changes", exact: true }).click();
  await expect(cards.first()).toContainText("Enquiry type");
  await expect(editor).toContainText("Revision 4");
  await editor.getByRole("link", { name: /Back to forms/ }).click();
  expect((await management(page, base + "/archive", "POST", { expectedRevision: 4 })).status).toBe(200);
  await forms.locator('uui-button[label="Refresh forms"]').click();
  await forms.getByRole("link", { name: "View form Studio demo", exact: true }).click();
  await expect(editor).toContainText("The saved definition is read-only");
  await expect(editor.getByRole("button", { name: "Add Short text", exact: true })).toBeDisabled();
  await capture(page, testInfo, "form-studio-archived");
});

test("Form Studio reads immutable version history and archives only confirmed saved revisions", async ({ page }, testInfo) => {
  const seed = await readSeed();
  await login(page, scenarioEditor(seed, "allowed"));
  const created = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "History demo", templateKey: "contact" });
  expect(created.status).toBe(201);
  const base = "/" + seed.homeKey + "/" + created.body!.summary.id;
  const archivePath = formsPath + base + "/archive";
  const versionsPath = formsPath + base + "/versions";
  expect((await management(page, "/" + foreignRoot + "/" + created.body!.summary.id + "/versions")).status).toBe(403);

  await page.goto(formsViewPath);
  const forms = page.getByTestId("inqivo-forms");
  await forms.getByRole("link", { name: "Edit form History demo" }).click();
  const editor = page.getByTestId("inqivo-form-editor");
  const cards = editor.getByTestId("inqivo-field-card");
  const history = editor.getByTestId("inqivo-version-history");
  const detail = editor.getByTestId("inqivo-version-detail");
  const archive = editor.locator('uui-button[label="Archive form"]');
  const confirm = page.locator("umb-confirm-modal");
  const assertArchiveDisabled = async () => {
    await expect(archive).toHaveJSProperty("disabled", true);
    await expect(archive).toHaveAttribute("disabled", "");
    await archive.evaluate(element => (element as HTMLElement).click());
    await expect(confirm).toHaveCount(0);
  };
  await expect(cards).toHaveCount(3);
  await editor.getByRole("button", { name: "Versions", exact: true }).click();
  await expect(history).toContainText("No published versions yet");
  await assertArchiveDisabled();
  await expectFullWidth(page, editor);
  await capture(page, testInfo, "versions-empty");

  await editor.getByRole("button", { name: "Builder", exact: true }).click();
  // The fallback icon uses the theme color, independently of the registered Umbraco icon set.
  const radio = editor.getByRole("button", { name: "Add Single choice", exact: true }).locator(".radio-icon");
  await expect(radio).toBeVisible();
  expect((await radio.boundingBox())!.width).toBeGreaterThan(0);

  // First publication and then a different saved draft with the same field IDs.
  await editor.locator('uui-button[label="Publish"]').click();
  await page.locator("umb-confirm-modal").getByRole("button", { name: "Publish version", exact: true }).click();
  await expect(editor).toContainText("Published v1");
  await cards.first().locator(".field-select").click();
  await editor.getByLabel("Field label").fill("Customer name");
  await assertArchiveDisabled();
  await editor.locator('uui-button[label="Save draft"]').click();
  await expect(editor.getByTestId("inqivo-unsaved")).toHaveCount(0);
  await editor.locator('uui-button[label="Publish"]').click();
  await page.locator("umb-confirm-modal").getByRole("button", { name: "Publish version", exact: true }).click();
  await expect(editor).toContainText("Published v2");

  // Fill just over one UI page using the existing scoped API, without adding any server contract.
  let revision = 4;
  for (let number = 3; number <= 11; number++) {
    const response = await management<FormDraft>(page, base + "/publish", "POST", { expectedRevision: revision });
    expect(response.status).toBe(200);
    expect(response.body?.summary.publishedVersionNumber).toBe(number);
    revision = response.body!.summary.revision;
  }
  await editor.locator('uui-button[label="Reload latest draft"]').click();
  await expect(editor).toContainText("Published v11");
  await cards.first().locator(".field-select").click();
  await editor.getByLabel("Field label").fill("Unsaved name");
  await editor.getByRole("button", { name: "Versions", exact: true }).click();
  await expect(history.getByRole("button", { name: /^View version / })).toHaveCount(10);
  await expect(history.getByRole("button", { name: "View version 11", exact: true })).toBeVisible();
  await expect(history.getByRole("button", { name: "View version 1", exact: true })).toHaveCount(0);
  await expect(history).toContainText("1–10 of 11");
  await history.getByRole("button", { name: "View version 11", exact: true }).click();
  await expect(detail).toContainText("Published snapshot · read-only");
  await expect(detail.getByTestId("inqivo-form-preview")).toContainText("Customer name");
  await expect(detail.getByTestId("preview-field").first().locator("input")).toBeDisabled();
  await capture(page, testInfo, "versions-current");

  await history.locator('uui-button[label="Next versions"]').click();
  await expect(history).toContainText("11–11 of 11");
  await history.getByRole("button", { name: "View version 1", exact: true }).click();
  await expect(detail.getByTestId("preview-field").first()).toContainText("Name");
  await expect(detail).not.toContainText("Customer name");
  await expect(detail).not.toContainText("Unsaved name");
  await expect(editor.getByTestId("inqivo-unsaved")).toBeVisible();
  await capture(page, testInfo, "version-snapshot");
  await page.setViewportSize({ width: 1000, height: 900 });
  await expectFullWidth(page, editor);
  await expect.poll(async () => {
    const list = await history.locator(".history-list").boundingBox();
    const snapshot = await detail.boundingBox();
    return !!list && !!snapshot && Math.abs(list.x - snapshot.x) <= 2 && snapshot.y >= list.y + list.height - 1;
  }).toBe(true);
  await capture(page, testInfo, "versions-stacked");
  await page.setViewportSize({ width: 1440, height: 900 });
  await history.locator('uui-button[label="Previous versions"]').click();
  await expect(history).toContainText("1–10 of 11");
  await expect(detail.getByTestId("inqivo-form-preview")).toHaveCount(0);
  await editor.getByRole("button", { name: "Builder", exact: true }).click();
  await expect(editor.getByLabel("Field label")).toHaveValue("Unsaved name");
  await assertArchiveDisabled();
  // Revert the local edit without writing a revision.
  await editor.getByLabel("Field label").fill("Customer name");
  await expect(editor.getByTestId("inqivo-unsaved")).toHaveCount(0);

  // Cancellation has no mutation. A concurrent writer after confirmation must cause a 409.
  let archiveRequests = 0;
  page.on("request", request => {
    if (new URL(request.url()).pathname === archivePath && request.method() === "POST") archiveRequests++;
  });
  await archive.click();
  await expect(confirm).toContainText("Archive cannot be undone in V1");
  await capture(page, testInfo, "archive-confirm");
  await confirm.getByRole("button", { name: "Cancel", exact: true }).click();
  await expect(confirm).toHaveCount(0);
  expect(archiveRequests).toBe(0);
  await archive.click();
  const current = await management<FormDraft>(page, base);
  const concurrent = await management<FormDraft>(page, base, "PUT", {
    expectedRevision: revision, displayName: "History demo", definition: { ...current.body!.definition, successMessage: "Updated elsewhere" },
  });
  expect(concurrent.status).toBe(200);
  const conflictResponse = page.waitForResponse(response => new URL(response.url()).pathname === archivePath && response.request().method() === "POST");
  await confirm.getByRole("button", { name: "Archive form", exact: true }).click();
  const conflict = await conflictResponse;
  expect(conflict.status()).toBe(409);
  expect(conflict.request().postDataJSON()).toEqual({ expectedRevision: revision });
  await expect(editor.getByRole("alert")).toContainText("Reload the latest draft");
  await assertArchiveDisabled();
  expect((await management<FormDraft>(page, base)).body?.summary.archivedUtc ?? null).toBeNull();
  await editor.locator('uui-button[label="Reload latest draft"]').click();
  revision = concurrent.body!.summary.revision;
  await expect(editor).toContainText("Revision " + revision);
  await archive.click();
  const archivedResponse = page.waitForResponse(response => new URL(response.url()).pathname === archivePath && response.request().method() === "POST");
  await confirm.getByRole("button", { name: "Archive form", exact: true }).click();
  const archived = await archivedResponse;
  expect(archived.status()).toBe(200);
  expect(archived.request().postDataJSON()).toEqual({ expectedRevision: revision });
  expect((await archived.json() as FormDraft).summary).toMatchObject({ revision: revision + 1, publishedVersionNumber: 11 });
  expect(archiveRequests).toBe(2);
  await expect(editor).toContainText("Form archived. Published versions and history are retained");
  await expect(archive).toHaveCount(0);
  await expect(editor.locator('uui-button[label="Publish"]')).toHaveJSProperty("disabled", true);
  await expect(editor.getByRole("button", { name: "Add Short text", exact: true })).toBeDisabled();
  await editor.getByRole("button", { name: "Versions", exact: true }).click();
  await history.getByRole("button", { name: "View version 11", exact: true }).click();
  await expect(detail).toContainText("Customer name");
  await capture(page, testInfo, "archived-history");
  await editor.getByRole("link", { name: /Back to forms/ }).click();
  await expect(forms.getByTestId("inqivo-forms-table").getByRole("row", { name: /History demo/ })).toContainText("Archived");
  await forms.getByRole("link", { name: "View form History demo" }).click();
  await editor.getByRole("button", { name: "Versions", exact: true }).click();
  await expect(history.getByRole("button", { name: "View version 11", exact: true })).toBeVisible();

  // Simulate a permission change at the UI boundary after an authorized list read; native denial is tested above.
  const deniedUrl = "**" + versionsPath + "/11";
  await page.route(deniedUrl, route => route.fulfill({ status: 403, body: "private diagnostic" }));
  await history.getByRole("button", { name: "View version 11", exact: true }).click();
  await expect(editor.getByRole("alert")).toContainText("You no longer have access");
  await expect(editor.getByRole("alert")).not.toContainText("private diagnostic");
  await expect(history).toHaveCount(0);
  await expect(editor.getByTestId("inqivo-field-canvas")).toHaveCount(0);
  await expect(editor.getByRole("heading", { name: "Form Studio" })).toBeVisible();
  await page.unroute(deniedUrl);
});


test("published Inqivo form renders and submits through the native anonymous page route", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  await login(page, scenarioEditor(seed, "allowed"));
  const created = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Get in touch", templateKey: "contact" });
  expect(created.status).toBe(201);
  const draft = created.body!;
  const path = "/" + seed.homeKey + "/" + draft.summary.id;
  const definition = {
    ...draft.definition, submitLabel: "Send enquiry", successMessage: "Thank you. Your enquiry has been received.",
    fields: [...draft.definition.fields, {
      id: "a9999999-0000-4000-8000-000000000001", kind: "consent", label: "I agree to be contacted about this enquiry",
      required: true, helpText: "We will use your details to respond to your message.", options: [],
    }, {
      id: "a9999999-0000-4000-8000-000000000002", kind: "checkboxes", label: "Topics", required: true,
      helpText: "Choose the topics you want to discuss.", options: [
        { id: "a9999999-0000-4000-8000-000000000010", label: "Product updates" },
        { id: "a9999999-0000-4000-8000-000000000011", label: "<b>Other</b>" },
      ],
    }],
  };
  const saved = await management<FormDraft>(page, path, "PUT", { expectedRevision: 1, displayName: "Get in touch", definition });
  expect(saved.status).toBe(200);
  const url = "/ci-article/?inqivoForm=" + draft.summary.id;
  const otherPage = "/?inqivoForm=" + draft.summary.id;
  const visitorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL, viewport: { width: 1440, height: 900 } });
  try {
    const visitor = await visitorContext.newPage();
    const region = visitor.locator(".inqivo-form");
    const form = region.locator("form");
    await visitor.goto(url);
    await expect(region).toHaveCount(0);
    const published = await management<FormDraft>(page, path + "/publish", "POST", { expectedRevision: 2 });
    expect(published.status).toBe(200);
    const response = await visitor.goto(url);
    expect(response?.status()).toBe(200);
    expect(response?.headers()["cache-control"]).toContain("no-store");
    await expect(region.getByRole("heading", { name: "Get in touch" })).toBeVisible();
    await expect(form).toHaveAttribute("method", "post");
    await expect(form).toHaveAttribute("enctype", "application/x-www-form-urlencoded");
    await expect(region.getByLabel("Name", { exact: false })).toBeVisible();
    await expect(region.getByLabel("Email", { exact: false })).toHaveAttribute("type", "email");
    const topics = region.getByRole("group", { name: /Topics.*choose at least one/ });
    await expect(topics).toBeVisible();
    await expect(topics.getByRole("checkbox", { name: "<b>Other</b>", exact: true })).toBeVisible();
    await expect(topics.locator("b")).toHaveCount(0);
    await expect(region.locator(".inqivo-form__required-note")).toHaveText("Fields marked with * are required.");
    await capture(visitor, testInfo, "public-form-desktop");
    await visitor.setViewportSize({ width: 390, height: 844 });
    await expect.poll(() => visitor.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth)).toBe(true);
    await capture(visitor, testInfo, "public-form-mobile");
    await visitor.setViewportSize({ width: 1440, height: 900 });

    // The browser runs the real SurfaceController, not a mocked public API.
    // Disable HTML constraint validation once to exercise server-side errors.
    await form.evaluate(node => (node as HTMLFormElement).noValidate = true);
    const invalid = await Promise.all([visitor.waitForNavigation(), region.getByRole("button", { name: "Send enquiry" }).click()]);
    expect(invalid[0]?.headers()["cache-control"]).toContain("no-store");
    const summary = region.getByRole("alert");
    await expect(summary).toContainText("Please check your answers");
    await expect(region.locator(".inqivo-form__error")).toHaveCount(5);
    await expect(summary.getByRole("link")).toHaveCount(5);
    // Follow summary links using the keyboard; they must move focus to the actual control.
    const nameInput = region.getByLabel("Name", { exact: false });
    const nameError = summary.getByRole("link", { name: /Name:.*required/ });
    await nameError.focus();
    await nameError.press("Enter");
    await expect(nameInput).toBeFocused();
    await expect(nameInput).toHaveAttribute("aria-invalid", "true");
    const topicInput = topics.getByRole("checkbox", { name: "Product updates", exact: true });
    const topicError = summary.getByRole("link", { name: /Topics:.*required/ });
    await expect(topicInput).toHaveAccessibleDescription("Choose the topics you want to discuss. This field is required.");
    await topicError.focus();
    await topicError.press("Enter");
    await expect(topicInput).toBeFocused();
    await expect(topicInput).toHaveAttribute("aria-invalid", "true");
    await capture(visitor, testInfo, "public-form-validation");
    await topicInput.press("Space");
    await expect(topicInput).toBeChecked();
    await region.getByLabel("Name", { exact: false }).fill("Casey Example");
    await region.getByLabel("Email", { exact: false }).fill("casey@example.invalid");
    await region.getByLabel("Message", { exact: false }).fill("=1+1 (synthetic enquiry for CI)");
    await region.getByLabel("I agree to be contacted", { exact: false }).check();

    // Retain only synthetic values and the opaque request inputs within the isolated test.
    // Do not log tokens or payloads, even on assertion failures.
    const entries = await form.evaluate(node => Array.from(new FormData(node as HTMLFormElement).entries(), ([key, value]) => [key, String(value)] as [string, string]));
    const post = async (target: string, values: [string, string][], origin?: string) => {
      const result = await visitorContext.request.post(target, {
        data: new URLSearchParams(values).toString(), maxRedirects: 0,
        headers: { "content-type": "application/x-www-form-urlencoded", ...(origin ? { origin } : {}) },
      });
      return result;
    };
    const trap = entries.map(([key, value]): [string, string] => [key, key === "inqivo.website" ? "bot" : value]);
    expect((await post(url, trap)).status()).toBe(400);
    expect((await post(url, entries, "https://other.invalid")).status()).toBe(400);
    expect((await post(otherPage, entries)).status()).toBe(400);
    const noCsrf = entries.filter(([key]) => key !== "__RequestVerificationToken");
    expect((await post(url, noCsrf)).status()).toBe(400);

    const accepted = await Promise.all([visitor.waitForNavigation(), region.getByRole("button", { name: "Send enquiry" }).click()]);
    expect(accepted[0]?.status()).toBe(200);
    expect(accepted[0]?.headers()["cache-control"]).toContain("no-store");
    await expect(region.getByRole("status")).toHaveText("Thank you. Your enquiry has been received.");
    await expect(form).toHaveCount(0);
    await capture(visitor, testInfo, "public-form-success");
    const duplicate = await post(url, entries);
    expect(duplicate.status()).toBe(200);
    expect((await duplicate.text()).includes("Thank you. Your enquiry has been received.")).toBe(true);
    const changed = entries.map(([key, value]): [string, string] => [key, key === "inqivo.field." + draft.definition.fields[0].id ? "Different example" : value]);
    expect((await post(url, changed)).status()).toBe(409);

    const next = await management<FormDraft>(page, path + "/publish", "POST", { expectedRevision: 3 });
    expect(next.status).toBe(200);
    expect((await post(url, entries)).status()).toBe(409);
    await visitor.goto(url);
    await expect(form).toBeVisible();
    const latest = await form.evaluate(node => Array.from(new FormData(node as HTMLFormElement).entries(), ([key, value]) => [key, String(value)] as [string, string]));
    expect((await management(page, path + "/archive", "POST", { expectedRevision: 4 })).status).toBe(200);
    expect((await post(url, latest)).status()).toBe(404);
    await visitor.goto(url);
    await expect(region).toHaveCount(0);

    // The actual anonymous acceptance is now visible exactly once to the permitted group, after archive/republish.
    type InboxRow = { id: string; formId: string; formName: string; versionNumber: number; acceptedUtc: string };
    const readInbox = <T = unknown>(relative: string) => management<T>(page, relative, "GET", undefined, inboxPath);
    const scoped = await readInbox<{ total: number; items: InboxRow[] }>("/" + seed.homeKey + "?formId=" + draft.summary.id);
    expect(scoped.status).toBe(200);
    expect(scoped.cacheControl).toContain("no-store");
    expect(scoped.body?.total).toBe(1);
    const item = scoped.body!.items[0];
    expect(item).toMatchObject({ formId: draft.summary.id, formName: "Get in touch", versionNumber: 1 });
    expect(JSON.stringify(scoped.body)).not.toContain("casey@example.invalid");
    expect((await readInbox("/" + foreignRoot + "/" + item.id)).status).toBe(403);
    expect((await readInbox("/" + seed.homeKey + "?pageSize=101")).status).toBe(400);
    expect((await readInbox("/" + seed.homeKey + "/" + item.id)).cacheControl).toContain("no-store");
    const exportResponse = async (relative: string) => {
      const token = readRememberedBearer(page);
      if (!token) throw new Error("No backoffice access token handle captured.");
      return page.evaluate(async ({ url, token }) => {
        const response = await fetch(url, { headers: { Authorization: "Bearer " + token, Accept: "text/csv" }, credentials: "include", cache: "no-store" });
        return { status: response.status, cacheControl: response.headers.get("cache-control"), type: response.headers.get("content-type"),
          disposition: response.headers.get("content-disposition"), csv: response.ok ? await response.text() : null };
      }, { url: inboxPath + relative, token });
    };
    expect((await exportResponse("/" + foreignRoot + "/export?formId=" + draft.summary.id)).status).toBe(403);
    expect((await exportResponse("/" + seed.homeKey + "/export")).status).toBe(400);
    const emptyExport = await exportResponse("/" + seed.homeKey + "/export?formId=" + draft.summary.id + "&before=" + item.acceptedUtc.slice(0, 10));
    expect(emptyExport.status).toBe(200);
    expect(emptyExport.cacheControl).toContain("no-store");
    expect(emptyExport.type).toContain("text/csv");
    expect(emptyExport.disposition).toContain("inqivo-submissions.csv");
    expect(emptyExport.csv).toContain("Published form name");
    expect(emptyExport.csv).not.toContain("casey@example.invalid");
    const completeExport = await exportResponse("/" + seed.homeKey + "/export?formId=" + draft.summary.id);
    expect(completeExport.status).toBe(200);
    expect(completeExport.csv).toContain("Casey Example");
    expect(completeExport.csv).toContain("\"'=1+1 (synthetic enquiry for CI)\"");
    const otherForm = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Other records demo", templateKey: "blank" });
    expect(otherForm.status).toBe(201);
    await page.goto(hubPath);
    const navigation = page.getByTestId("umbfy-navigation").locator('[data-group="umbfyInqivo"]');
    await expect(navigation.getByRole("link", { name: "Submissions", exact: true })).toHaveCount(0);
    await navigation.getByRole("link", { name: "Forms", exact: true }).click();
    const formNavigation = navigation.getByTestId("inqivo-form-navigation");
    const otherLink = formNavigation.getByRole("link", { name: "Other records demo", exact: true });
    const formLink = formNavigation.getByRole("link", { name: "Get in touch", exact: true });
    await expect(otherLink).toHaveAttribute("href", formsViewPath + "/" + seed.homeKey + "/" + otherForm.body!.summary.id);
    // An archive changes the form status, not its accessible navigation name or records address.
    await expect(formLink).toHaveAttribute("href", formsViewPath + "/" + seed.homeKey + "/" + item.formId);
    await expect(formLink.getByText("Archived", { exact: true })).toBeVisible();
    await expect(formLink).toHaveAccessibleDescription("Archived");
    await capture(page, testInfo, "form-navigation-tree");
    await otherLink.click();
    const workspace = page.getByTestId("inqivo-form-editor");
    const tabs = workspace.getByTestId("inqivo-form-tabs");
    await tabs.getByRole("button", { name: "Records", exact: true }).click();
    const inbox = page.getByTestId("inqivo-submissions");
    await expect(inbox.getByTestId("inqivo-inbox-empty")).toBeVisible();
    await expect(inbox).not.toContainText("Get in touch");
    await formLink.click();
    await expect(formLink).toHaveAttribute("aria-current", "page");
    await expect(tabs.getByRole("button", { name: "Form fields", exact: true })).toHaveAttribute("aria-pressed", "true");
    await tabs.getByRole("button", { name: "Records", exact: true }).click();
    await expect(inbox.getByTestId("inqivo-inbox-table")).toContainText("Get in touch");
    await expectFullWidth(page, workspace);
    await expect(inbox.getByTestId("inqivo-inbox-table")).not.toContainText("Casey Example");
    await expect(inbox.getByLabel("Form", { exact: true })).toHaveCount(0);
    await expect(inbox.getByLabel("Site", { exact: true })).toHaveCount(0);
    await expect(inbox.getByTestId("inqivo-inbox-table").getByRole("row")).toHaveCount(2);
    await capture(page, testInfo, "form-records-tab");
    const exportAction = inbox.getByRole("button", { name: "Export CSV", exact: true });
    await expect(exportAction).toHaveAttribute("aria-disabled", "false");
    await exportAction.click();
    const confirmExport = page.locator("umb-confirm-modal");
    await expect(confirmExport).toContainText("Get in touch");
    await expect(confirmExport).toContainText("personal information");
    await capture(page, testInfo, "submissions-export-confirmation");
    await confirmExport.getByRole("button", { name: "Cancel", exact: true }).click();
    await expect(confirmExport).toHaveCount(0);
    await expect(exportAction).toHaveAttribute("aria-disabled", "false");
    await exportAction.click();
    const exportRequest = page.waitForResponse(response => new URL(response.url()).pathname === inboxPath + "/" + seed.homeKey + "/export", { timeout: 15000 });
    await confirmExport.getByRole("button", { name: "Prepare CSV", exact: true }).click();
    expect((await exportRequest).status()).toBe(200);
    await expect(inbox.getByRole("status")).toContainText("CSV is ready");
    const downloadLink = inbox.getByRole("link", { name: "Download CSV", exact: true });
    await expect(downloadLink).toBeVisible();
    await capture(page, testInfo, "submissions-export-ready");
    const [download] = await Promise.all([
      page.waitForEvent("download", { timeout: 15000 }),
      downloadLink.click(),
    ]);
    expect(download.suggestedFilename()).toBe("inqivo-submissions.csv");
    const csv = await readFile(await download.path(), "utf8");
    expect(csv).toContain("Casey Example");
    expect(csv).toContain("We will use your details to respond to your message.");
    expect(csv).toContain("\"'=1+1 (synthetic enquiry for CI)\"");
    expect(csv).toContain(item.id);
    await download.delete();
    await expect(downloadLink).toHaveCount(0);
    await expect(exportAction).toHaveAttribute("aria-disabled", "false");
    const tableWidth = (await inbox.getByTestId("inqivo-inbox-table").boundingBox())!.width;
    const openDetail = inbox.getByRole("button", { name: "View submission " + item.id });
    await openDetail.click();
    // Native modal manager renders the right-hand sidebar outside the inbox, leaving its table full width.
    const detail = page.locator("umbfy-inqivo-submission-details-modal");
    await expect(detail.getByTestId("inqivo-submission-detail")).toBeVisible();
    await expect(detail).toContainText("Casey Example");
    await expect(detail).toContainText("casey@example.invalid");
    await expect(detail).toContainText("Granted");
    await expect(detail).toContainText("We will use your details to respond to your message.");
    await expect(inbox.getByTestId("inqivo-submission-detail")).toHaveCount(0);
    await expect.poll(async () => Math.abs((await inbox.getByTestId("inqivo-inbox-table").boundingBox())!.width - tableWidth)).toBeLessThan(24);
    await expect.poll(async () => {
      const box = await detail.boundingBox();
      return !!box && box.x > 0 && Math.abs(box.x + box.width - page.viewportSize()!.width) < 24;
    }).toBe(true);
    await expect(detail.locator('uui-button[label="Close submission"]')).toBeInViewport({ ratio: 1 });
    await capture(page, testInfo, "submission-native-sidebar");
    await page.context().grantPermissions(["clipboard-read", "clipboard-write"]);
    await detail.locator('uui-button[label="Copy reference"]').click();
    await expect(detail.getByRole("status")).toContainText("Reference copied.");
    expect(await page.evaluate(() => navigator.clipboard.readText())).toBe(item.id);
    const lookup = "**" + inboxPath + "/" + seed.homeKey + "/" + item.id;
    const refreshed = page.waitForResponse(response => new URL(response.url()).pathname === inboxPath + "/" + seed.homeKey + "/" + item.id);
    await detail.locator('uui-button[label="Refresh details"]').click();
    expect((await refreshed).status()).toBe(200);
    await expect(detail).toContainText("Casey Example");
    await detail.getByTestId("inqivo-consent-evidence").scrollIntoViewIfNeeded();
    await expect(detail.getByText("We will use your details to respond to your message.")).toBeInViewport();
    await expect(detail.locator('uui-button[label="Close submission"]')).toBeInViewport({ ratio: 1 });
    await capture(page, testInfo, "submission-sidebar-consent");
    await page.setViewportSize({ width: 1000, height: 900 });
    await expect.poll(async () => (await detail.boundingBox())?.width ?? Infinity).toBeLessThanOrEqual(1000);
    await capture(page, testInfo, "submission-sidebar-narrow");
    await detail.locator('uui-button[label="Close submission"]').click();
    await expect(detail).toHaveCount(0);
    await expect(openDetail).toBeFocused();
    await page.setViewportSize({ width: 1440, height: 900 });
    await expect(openDetail).toBeFocused();
    // Reopen using the restored keyboard focus; Escape must restore it too.
    await page.keyboard.press("Enter");
    await expect(detail).toContainText("Casey Example");
    await page.keyboard.press("Escape");
    await expect(detail).toHaveCount(0);
    await expect(openDetail).toBeFocused();
    await inbox.getByLabel("Before (UTC)").fill(item.acceptedUtc.slice(0, 10));
    await inbox.getByRole("button", { name: "Apply filters" }).click();
    await expect(inbox.getByTestId("inqivo-inbox-empty")).toBeVisible();
    await capture(page, testInfo, "submissions-filtered-empty");
    await inbox.locator('uui-button[label="Clear filters"]').click();
    await expect(inbox.getByTestId("inqivo-inbox-table")).toContainText("Get in touch");
    // Revocation during an already-open sidebar must clear the sensitive data and the underlying list.
    await inbox.getByRole("button", { name: "View submission " + item.id }).click();
    await expect(detail).toContainText("Casey Example");
    await page.route(lookup, route => route.fulfill({ status: 403, body: "private diagnostic" }));
    await detail.locator('uui-button[label="Refresh details"]').click();
    await expect(inbox.getByRole("alert")).toContainText("You do not have permission to read submissions");
    await expect(inbox.getByTestId("inqivo-inbox-table")).toHaveCount(0);
    await expect(detail).toHaveCount(0);
    await page.unroute(lookup);
    // The initial detail read independently fails closed too.
    await inbox.locator('uui-button[label="Refresh submissions"]').click();
    await expect(inbox.getByTestId("inqivo-inbox-table")).toContainText("Get in touch");
    await page.route(lookup, route => route.fulfill({ status: 403, body: "private diagnostic" }));
    await inbox.getByRole("button", { name: "View submission " + item.id }).click();
    await expect(inbox.getByRole("alert")).toContainText("You do not have permission to read submissions");
    await expect(inbox.getByRole("alert")).not.toContainText("private diagnostic");
    await expect(inbox.getByTestId("inqivo-inbox-table")).toHaveCount(0);
    await expect(detail).toHaveCount(0);
    await page.unroute(lookup);

    // Export permission alone must not authorize erasure or disclose audit metadata, even by direct calls.
    const exportOnlyContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL, viewport: { width: 1440, height: 900 } });
    const erasePath = "/" + seed.homeKey + "/" + item.id + "/erase";
    const historyPath = "/" + seed.homeKey + "/deletion-history";
    const eraseBody = { formId: item.formId, confirmed: true };
    try {
      const limited = await exportOnlyContext.newPage();
      await login(limited, scenarioEditor(seed, "exportOnly"));
      expect((await management<{ allowed: boolean }>(limited, "/" + seed.homeKey + "/export-access", "GET", undefined, inboxPath)).body?.allowed).toBe(true);
      expect((await management<{ allowed: boolean }>(limited, "/" + seed.homeKey + "/delete-access", "GET", undefined, inboxPath)).body?.allowed).toBe(false);
      expect((await management(limited, erasePath, "POST", eraseBody, inboxPath)).status).toBe(403);
      expect((await management(limited, historyPath, "GET", undefined, inboxPath)).status).toBe(403);
      await limited.goto(formsViewPath + "/" + seed.homeKey + "/" + item.formId);
      await limited.getByTestId("inqivo-form-tabs").getByRole("button", { name: "Records", exact: true }).click();
      const limitedInbox = limited.getByTestId("inqivo-submissions");
      await expect(limitedInbox.getByTestId("inqivo-inbox-table")).toContainText("Get in touch");
      await limitedInbox.getByRole("button", { name: "View submission " + item.id }).click();
      const limitedDetail = limited.locator("umbfy-inqivo-submission-details-modal");
      await expect(limitedDetail).toContainText("Casey Example");
      await expect(limitedDetail.locator('uui-button[label="Delete submission"]')).toHaveCount(0);
      await capture(limited, testInfo, "submission-delete-denied");
    } finally { await exportOnlyContext.close(); }

    // Authorization, explicit confirmation, and exact form/site scope are enforced by the real API.
    expect((await management(page, "/" + foreignRoot + "/" + item.id + "/erase", "POST", eraseBody, inboxPath)).status).toBe(403);
    expect((await management(page, erasePath, "POST", { ...eraseBody, confirmed: false }, inboxPath)).status).toBe(400);
    expect((await management(page, erasePath, "POST", { ...eraseBody, formId: "00000000-0000-0000-0000-000000000001" }, inboxPath)).status).toBe(404);
    expect((await readInbox<{ total: number }>(historyPath)).body?.total).toBe(0);
    await inbox.locator('uui-button[label="Refresh submissions"]').click();
    await expect(inbox.getByTestId("inqivo-inbox-table")).toContainText("Get in touch");
    await inbox.getByRole("button", { name: "View submission " + item.id }).click();
    await expect(detail).toContainText("Casey Example");
    const deleteAction = detail.locator('uui-button[label="Delete submission"]');
    await expect(deleteAction).toBeVisible();
    await capture(page, testInfo, "submission-delete-action");
    await deleteAction.click();
    const confirmDelete = page.locator("umb-confirm-modal");
    await expect(confirmDelete).toContainText("cannot be undone");
    await capture(page, testInfo, "submission-delete-confirmation");
    await confirmDelete.getByRole("button", { name: "Cancel", exact: true }).click();
    await expect(confirmDelete).toHaveCount(0);
    await expect(detail).toContainText("Casey Example");
    expect((await readInbox("/" + seed.homeKey + "/" + item.id)).status).toBe(200);
    expect((await readInbox<{ total: number }>(historyPath)).body?.total).toBe(0);
    await expect(deleteAction).toBeEnabled();
    await deleteAction.click();
    const erasure = page.waitForResponse(response =>
      new URL(response.url()).pathname === inboxPath + erasePath && response.request().method() === "POST", { timeout: 15000 });
    await confirmDelete.getByRole("button", { name: "Permanently delete", exact: true }).click();
    const erasedResponse = await erasure;
    expect(erasedResponse.status()).toBe(204);
    expect(erasedResponse.headers()["cache-control"]).toContain("no-store");
    await expect(detail).toHaveCount(0);
    await expect(inbox.getByTestId("inqivo-inbox-empty")).toBeVisible();
    await expect(inbox.getByRole("status")).toContainText("Submission permanently deleted");
    expect((await readInbox("/" + seed.homeKey + "/" + item.id)).status).toBe(404);
    expect((await management(page, erasePath, "POST", eraseBody, inboxPath)).status).toBe(404);
    const afterErase = await exportResponse("/" + seed.homeKey + "/export?formId=" + item.formId);
    expect(afterErase.status).toBe(200);
    expect(afterErase.csv).not.toContain("Casey Example");
    expect(afterErase.csv).not.toContain(item.id);
    const history = await readInbox<{ total: number; items: { id: string; actorKey: string; deletedUtc: string }[] }>(historyPath);
    expect(history.status).toBe(200);
    expect(history.cacheControl).toContain("no-store");
    expect(history.body?.total).toBe(1);
    expect(history.body?.items[0]?.actorKey).toBe(seed.inqivoEditors?.allowed?.key);
    expect(Object.keys(history.body!.items[0]).sort()).toEqual(["actorKey", "deletedUtc", "id"]);
    expect(JSON.stringify(history.body)).not.toContain(item.id);
    expect(JSON.stringify(history.body)).not.toContain("Casey Example");
    expect((await readInbox("/" + foreignRoot + "/deletion-history")).status).toBe(403);
    await inbox.locator('uui-button[label="Site deletion history"]').click();
    const auditPanel = inbox.getByTestId("inqivo-deletion-history");
    await expect(auditPanel.getByRole("row")).toHaveCount(2);
    await expect(auditPanel).not.toContainText("Casey Example");
    await capture(page, testInfo, "submission-deletion-history");
  } finally {
    await visitorContext.close();
  }
});

test("section access without the explicit inbox group cannot read submissions", async ({ page }, testInfo) => {
  const seed = await readSeed();
  await login(page, scenarioEditor(seed, "formsOnly"));
  expect((await management(page, "/sites")).status).toBe(200);
  expect((await management(page, "/sites", "GET", undefined, inboxPath)).status).toBe(403);
  expect((await management(page, "/" + seed.homeKey, "GET", undefined, inboxPath)).status).toBe(403);
  expect((await management(page, "/" + seed.homeKey + "/00000000-0000-0000-0000-000000000001", "GET", undefined, inboxPath)).status).toBe(403);
  const permissionForm = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Permission test form", templateKey: "blank" });
  expect(permissionForm.status).toBe(201);
  await page.goto(formsViewPath + "/" + seed.homeKey + "/" + permissionForm.body!.summary.id);
  await page.getByTestId("inqivo-form-tabs").getByRole("button", { name: "Records", exact: true }).click();
  const inbox = page.getByTestId("inqivo-submissions");
  await expect(inbox.getByRole("alert")).toContainText("You do not have permission to read submissions");
  await expect(inbox.getByTestId("inqivo-inbox-table")).toHaveCount(0);
  await expect(inbox.getByRole("button", { name: "Export CSV", exact: true })).toHaveCount(0);
  expect((await management(page, "/" + seed.homeKey + "/export?formId=00000000-0000-0000-0000-000000000001", "GET", undefined, inboxPath)).status).toBe(403);
  expect((await management(page, "/" + seed.homeKey + "/00000000-0000-0000-0000-000000000001/erase", "POST",
    { formId: "00000000-0000-0000-0000-000000000001", confirmed: true }, inboxPath)).status).toBe(403);
  expect((await management(page, "/" + seed.homeKey + "/deletion-history", "GET", undefined, inboxPath)).status).toBe(403);
  await capture(page, testInfo, "submissions-permission-denied");
  const summary = await management<{ submissions?: unknown; leads?: unknown; workflows?: unknown }>(page, "/" + seed.homeKey + analyticsQuery(), "GET", undefined, analyticsPath);
  expect(summary.status).toBe(200);
  expect(summary.body?.submissions ?? null).toBeNull();
  expect(summary.body?.leads).toBeTruthy();
  expect(summary.body?.workflows ?? null).toBeNull();
  await page.goto(analyticsViewPath);
  const analytics = page.getByTestId("inqivo-analytics");
  await expect(analytics.getByTestId("inqivo-analytics-leads")).toBeVisible();
  await expect(analytics.getByTestId("inqivo-analytics-submissions")).toHaveCount(0);
  await expect(analytics.getByTestId("inqivo-analytics-workflows")).toHaveCount(0);
  await capture(page, testInfo, "analytics-lead-only");
});


test("read-only group can read submissions but cannot export even via direct API", async ({ page }, testInfo) => {
  const seed = await readSeed();
  await login(page, scenarioEditor(seed, "readOnly"));
  expect((await management(page, "/" + seed.homeKey, "GET", undefined, inboxPath)).status).toBe(200);
  const analytics = await management<{ submissions?: unknown; leads?: unknown; workflows?: unknown }>(page, "/" + seed.homeKey + analyticsQuery(), "GET", undefined, analyticsPath);
  expect(analytics.status).toBe(200);
  expect(analytics.body?.submissions).toBeTruthy();
  expect(analytics.body?.leads).toBeTruthy();
  expect(analytics.body?.workflows ?? null).toBeNull();
  const capability = await management<{ allowed: boolean }>(page, "/" + seed.homeKey + "/export-access", "GET", undefined, inboxPath);
  expect(capability.status).toBe(200);
  expect(capability.body?.allowed).toBe(false);
  expect((await management(page, "/" + seed.homeKey + "/export?formId=00000000-0000-0000-0000-000000000001", "GET", undefined, inboxPath)).status).toBe(403);
  const permissionForm = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Read permission test form", templateKey: "blank" });
  expect(permissionForm.status).toBe(201);
  await page.goto(formsViewPath + "/" + seed.homeKey + "/" + permissionForm.body!.summary.id);
  await page.getByTestId("inqivo-form-tabs").getByRole("button", { name: "Records", exact: true }).click();
  const inbox = page.getByTestId("inqivo-submissions");
  await expect(inbox.getByTestId("inqivo-inbox-table").or(inbox.getByTestId("inqivo-inbox-empty"))).toBeVisible();
  await expect(inbox.getByRole("button", { name: "Export CSV", exact: true })).toHaveCount(0);
  expect((await management<{ allowed: boolean }>(page, "/" + seed.homeKey + "/delete-access", "GET", undefined, inboxPath)).body?.allowed).toBe(false);
  expect((await management(page, "/" + seed.homeKey + "/00000000-0000-0000-0000-000000000001/erase", "POST",
    { formId: "00000000-0000-0000-0000-000000000001", confirmed: true }, inboxPath)).status).toBe(403);
  await expect(inbox.locator('uui-button[label="Site deletion history"]')).toHaveCount(0);
  await capture(page, testInfo, "submissions-export-read-only");
});


test("native administrator can create and edit workflows without configured operation grants", async ({ page }, testInfo) => {
  const seed = await readSeed();
  const workflowPath = "/umbraco/management/api/v1/umbfy/inqivo/workflows";
  const leadPath = "/umbraco/management/api/v1/umbfy/inqivo/leads";
  await login(page, scenarioEditor(seed, "administrator"));
  expect((await readStatus(page)).status).toBe(200);
  const created = await management<FormDraft>(page, "/" + seed.homeKey, "POST", {
    displayName: "Administrator workflow regression", templateKey: "contact",
  });
  expect(created.status).toBe(201);
  const site = "/" + seed.homeKey;
  const root = site + "/" + created.body!.summary.id;
  expect((await management(page, root + "/publish", "POST", { expectedRevision: 1 })).status).toBe(200);
  const read = () => management<{ latestWorkflowVersion: number; canManage: boolean; actions: unknown[] }>(page, root, "GET", undefined, workflowPath);
  expect((await read()).body).toMatchObject({ canManage: true, latestWorkflowVersion: 0, actions: [] });
  expect((await management(page, root + "/executions", "GET", undefined, workflowPath)).status).toBe(200);
  expect((await management(page, site, "GET", undefined, inboxPath)).status).toBe(200);
  expect((await management(page, site + "/export-access", "GET", undefined, inboxPath)).body).toEqual({ allowed: true });
  expect((await management(page, site + "/delete-access", "GET", undefined, inboxPath)).body).toEqual({ allowed: true });
  expect((await management(page, site + "/access", "GET", undefined, leadPath)).body).toEqual({
    canManage: true, canDelete: true, canReadSubmissions: true, crmEnabled: true,
  });

  const analytics = await management<{ submissions?: unknown; leads?: unknown; workflows?: unknown }>(page, site + analyticsQuery(), "GET", undefined, analyticsPath);
  expect(analytics.status).toBe(200);
  expect(analytics.body?.submissions).toBeTruthy();
  expect(analytics.body?.leads).toBeTruthy();
  expect(analytics.body?.workflows).toBeTruthy();

  const email = created.body!.definition.fields.find(field => field.kind === "email")!.id;
  const name = created.body!.definition.fields.find(field => field.kind === "shortText")!.id;
  await page.goto(formsViewPath + root);
  await page.getByTestId("inqivo-form-tabs").getByRole("button", { name: "Workflows", exact: true }).click();
  const designer = page.getByTestId("inqivo-workflow-designer");
  const add = designer.getByRole("button", { name: "Add workflow action", exact: true });
  await expect(add).toBeEnabled();
  await add.click();
  const modal = page.locator("umbfy-inqivo-workflow-action-modal");
  await modal.getByLabel("Action type").selectOption("confirmation-email");
  await modal.getByLabel("Map recipient").selectOption(email);
  await modal.getByRole("button", { name: "Apply action", exact: true }).click();
  await expect(modal).toHaveCount(0);
  const publish = designer.locator('uui-button[label="Publish workflow"]');
  const confirm = page.locator("umb-confirm-modal");
  await expect(publish).toBeEnabled();
  await publish.click();
  await confirm.getByRole("button", { name: "Publish workflow", exact: true }).click();
  await expect(designer).toContainText("Workflow v1 published");

  const edit = designer.getByTestId("inqivo-workflow-action").locator('uui-button[label="Edit action"]');
  await expect(edit).toBeEnabled();
  await edit.click();
  await modal.getByLabel("Map name").selectOption(name);
  await capture(page, testInfo, "administrator-edit-workflow");
  await modal.getByRole("button", { name: "Apply action", exact: true }).click();
  await expect(modal).toHaveCount(0);
  await expect(publish).toBeEnabled();
  await publish.click();
  await confirm.getByRole("button", { name: "Publish workflow", exact: true }).click();
  await expect(designer).toContainText("Workflow v2 published");
  expect((await read()).body).toMatchObject({ canManage: true, latestWorkflowVersion: 2, actions: [{ providerAlias: "confirmation-email" }] });
  expect((await management(page, "/00000000-0000-0000-0000-000000000001/" + created.body!.summary.id, "GET", undefined, workflowPath)).status).toBe(403);
  await capture(page, testInfo, "administrator-workflow-published");
});

test("workflow designer scopes permissions, maps ordered actions in a sidebar and requires confirmation", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  const workflowPath = "/umbraco/management/api/v1/umbfy/inqivo/workflows";
  await login(page, scenarioEditor(seed, "allowed"));
  const created = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Workflow designer demo", templateKey: "contact" });
  expect(created.status).toBe(201);
  const root = "/" + seed.homeKey + "/" + created.body!.summary.id;
  const read = () => management<{ formVersionId: string | null; latestWorkflowVersion: number; canManage: boolean; deliveryEnabled: boolean; leadAutomationEnabled: boolean; webhookDeliveryEnabled: boolean; actions: Array<{ providerAlias: string; bindings: unknown[] }> }>(page, root, "GET", undefined, workflowPath);
  expect((await read()).body).toMatchObject({ formVersionId: null, canManage: true, deliveryEnabled: false, leadAutomationEnabled: false, webhookDeliveryEnabled: false, configurationLocked: false, paidActionsRestricted: false, actions: [] });
  expect((await management(page, root + "/publish", "POST", { expectedRevision: 1 })).status).toBe(200);
  const initial = await read();
  expect(initial.status).toBe(200);
  expect(initial.cacheControl).toContain("no-store");
  expect(initial.body).toMatchObject({ latestWorkflowVersion: 0, canManage: true, deliveryEnabled: false, configurationLocked: false, paidActionsRestricted: false, actions: [] });
  expect((await management(page, "/" + foreignRoot + "/" + created.body!.summary.id, "GET", undefined, workflowPath)).status).toBe(403);
  const email = created.body!.definition.fields.find(field => field.kind === "email")!.id;
  const name = created.body!.definition.fields.find(field => field.kind === "shortText")!.id;
  await page.goto(formsViewPath + root);
  await page.getByTestId("inqivo-form-tabs").getByRole("button", { name: "Workflows", exact: true }).click();
  const designer = page.getByTestId("inqivo-workflow-designer");
  await expect(designer).toContainText("Delivery disabled");
  await expect(designer).toContainText("Lead automation disabled.");
  await expect(designer).toContainText("Webhook delivery disabled.");
  const add = designer.getByRole("button", { name: "Add workflow action", exact: true });
  await expect(add).toBeEnabled();
  await add.click();
  const modal = page.locator("umbfy-inqivo-workflow-action-modal");
  await expect(modal.getByTestId("inqivo-workflow-action-sidebar")).toBeVisible();
  await modal.getByLabel("Action type").selectOption("notification-email");
  await expect(modal).toContainText("Recipients are configured by the host for this site.");
  const apply = modal.getByRole("button", { name: "Apply action", exact: true });
  await expect(apply).toBeEnabled();
  await modal.getByLabel("Action type").selectOption("confirmation-email");
  // Assert the real native button state inside the UUI shadow DOM, not the custom host.
  await expect(apply).toBeDisabled();
  await modal.getByLabel("Map recipient").selectOption(email);
  await expect(apply).toBeEnabled();
  await capture(page, testInfo, "workflow-action-sidebar");
  await apply.click();
  await expect(modal).toHaveCount(0);
  await add.click();
  await modal.getByLabel("Action type").selectOption("create-lead");
  await expect(modal).toContainText("Message mapping is reserved and not copied.");
  await modal.getByLabel("Map name").selectOption(name);
  await expect(apply).toBeEnabled();
  await apply.click();
  const cards = designer.getByTestId("inqivo-workflow-action");
  await expect(cards).toHaveCount(2);
  await cards.nth(1).locator('uui-button[label="Move action up"]').click();
  await expect(cards.first()).toContainText("Create lead");
  await cards.first().locator('uui-button[label="Remove action"]').click();
  const confirm = page.locator("umb-confirm-modal");
  await expect(confirm).toContainText("Remove workflow action?");
  await confirm.getByRole("button", { name: "Cancel", exact: true }).click();
  await expect(cards).toHaveCount(2);
  await add.click();
  await modal.getByLabel("Action type").selectOption("webhook");
  await expect(modal).toContainText("host-configured HTTPS endpoint");
  await expect(modal).toContainText("No submission values are sent");
  await expect(apply).toBeEnabled();
  await apply.click();
  await expect(cards).toHaveCount(3);
  await expect(cards.last()).toContainText("Send webhook");
  await designer.locator('uui-button[label="Publish workflow"]').click();
  await expect(confirm).toContainText("Publish workflow?");
  await capture(page, testInfo, "workflow-publish-confirmation");
  await confirm.getByRole("button", { name: "Publish workflow", exact: true }).click();
  await expect(designer).toContainText("Workflow v1 published");
  expect((await read()).body?.actions.map(action => action.providerAlias)).toEqual(["create-lead", "confirmation-email", "webhook"]);
  expect((await read()).body?.actions[2].bindings).toEqual([]);
  await capture(page, testInfo, "workflow-designer-published");
  const update = { formVersionId: initial.body!.formVersionId, expectedWorkflowVersion: 1, actions: [] };
  for (const scenario of ["readOnly", "formsOnly", "exportOnly"] as const) {
    const context = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
    try {
      const limited = await context.newPage();
      await login(limited, scenarioEditor(seed, scenario));
      const access = await management<{ canManage: boolean }>(limited, root, "GET", undefined, workflowPath);
      expect(access.status).toBe(scenario === "readOnly" ? 200 : 403);
      if (scenario === "readOnly") expect(access.body?.canManage).toBe(false);
      expect((await management(limited, root + "/publish", "POST", update, workflowPath)).status).toBe(403);
      await limited.goto(formsViewPath + root);
      await limited.getByTestId("inqivo-form-tabs").getByRole("button", { name: "Workflows", exact: true }).click();
      const limitedDesigner = limited.getByTestId("inqivo-workflow-designer");
      await expect(limitedDesigner).toContainText(scenario === "readOnly" ? "view-only workflow access" : "You do not have permission");
      await expect(limitedDesigner.locator('uui-button[label="Publish workflow"]')).toHaveCount(0);
    } finally { await context.close(); }
  }
  await designer.locator('uui-button[label="Disable workflow"]').click();
  await expect(confirm).toContainText("Disable workflow?");
  await confirm.getByRole("button", { name: "Disable workflow", exact: true }).click();
  await expect(designer).toContainText("Workflow v2 disabled");
  expect((await read()).body).toMatchObject({ latestWorkflowVersion: 2, actions: [], deliveryEnabled: false });
});


test("workflow execution diagnostics are read-only, form-scoped, redacted and erased with their submission", async ({ page, browser, request }, testInfo) => {
  const seed = await readSeed();
  const workflowPath = "/umbraco/management/api/v1/umbfy/inqivo/workflows";
  await login(page, scenarioEditor(seed, "allowed"));
  const created = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Workflow history demo", templateKey: "contact" });
  expect(created.status).toBe(201);
  const draft = created.body!;
  const root = "/" + seed.homeKey + "/" + draft.summary.id;
  const executions = root + "/executions";
  type Execution = { id: string; formVersionNumber: number; workflowVersionNumber: number; state: string; attemptCount: number; createdUtc: string; failureCode: string | null };
  const read = <T = unknown>(relative = executions) => management<T>(page, relative, "GET", undefined, workflowPath);
  expect((await request.get(workflowPath + executions, { maxRedirects: 0 })).status()).toBe(401);
  expect((await read()).body).toEqual({ total: 0, items: [] });
  expect((await management(page, root + "/publish", "POST", { expectedRevision: 1 })).status).toBe(200);
  const designer = await read<{ formVersionId: string }>(root);
  const email = draft.definition.fields.find(field => field.kind === "email")!.id;
  const name = draft.definition.fields.find(field => field.kind === "shortText")!.id;
  expect((await management(page, root + "/publish", "POST", {
    formVersionId: designer.body!.formVersionId, expectedWorkflowVersion: 0,
    actions: [{ id: "b9999999-0000-4000-8000-000000000001", providerAlias: "confirmation-email", bindings: [{ name: "recipient", fieldId: email }] },
      { id: "b9999999-0000-4000-8000-000000000002", providerAlias: "create-lead", bindings: [{ name: "name", fieldId: name }] }],
  }, workflowPath)).status).toBe(200);
  const visitorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const visitor = await visitorContext.newPage();
    await visitor.goto("/ci-article/?inqivoForm=" + draft.summary.id);
    const region = visitor.locator(".inqivo-form");
    await region.getByLabel("Name", { exact: false }).fill("Synthetic Workflow Visitor");
    await region.getByLabel("Email", { exact: false }).fill("workflow-visitor@example.invalid");
    await region.getByLabel("Message", { exact: false }).fill("Synthetic private workflow message");
    const accepted = await Promise.all([visitor.waitForNavigation(), region.getByRole("button", { name: draft.definition.submitLabel, exact: true }).click()]);
    expect(accepted[0]?.status()).toBe(200);
    await expect(region.getByRole("status")).toContainText(draft.definition.successMessage);
  } finally { await visitorContext.close(); }

  const history = await read<{ total: number; items: Execution[] }>();
  expect(history.status).toBe(200);
  expect(history.cacheControl).toContain("no-store");
  expect(history.body?.total).toBe(1);
  const entry = history.body!.items[0];
  expect(entry).toMatchObject({ formVersionNumber: 1, workflowVersionNumber: 1, state: "pending", attemptCount: 0, failureCode: null });
  expect((await read(executions + "?state=succeeded")).body).toEqual({ total: 0, items: [] });
  expect((await read(executions + "?executionId=" + entry.id)).body).toEqual(history.body);
  expect((await read(executions + "?pageSize=101")).status).toBe(400);
  expect((await read(executions + "?state=unknown")).status).toBe(400);
  expect((await read("/" + foreignRoot + "/" + draft.summary.id + "/executions/" + entry.id)).status).toBe(403);
  const unrelated = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: "Unrelated diagnostics form", templateKey: "blank" });
  expect(unrelated.status).toBe(201);
  expect((await read("/" + seed.homeKey + "/" + unrelated.body!.summary.id + "/executions/" + entry.id)).status).toBe(404);
  const details = await read<{ execution: Execution; configurationAvailable: boolean; steps: Array<{ providerAlias: string; state: string }> }>(executions + "/" + entry.id);
  expect(details.status).toBe(200);
  expect(details.cacheControl).toContain("no-store");
  expect(details.body?.configurationAvailable).toBe(true);
  expect(details.body?.steps.map(step => step.providerAlias)).toEqual(["confirmation-email", "create-lead"]);
  expect(details.body?.steps.map(step => step.state)).toEqual(["pending", "pending"]);
  const encoded = JSON.stringify(details.body);
  for (const forbidden of ["workflow-visitor@example.invalid", "Synthetic Workflow Visitor", "Synthetic private workflow message", "submissionId", "leaseToken", "definitionJson", "bindings", "valuesJson"]) expect(encoded).not.toContain(forbidden);
  expect((await management(page, executions + "/" + entry.id + "/retry", "POST", {}, workflowPath)).status).toBe(404);

  await page.goto(formsViewPath + root);
  await page.getByTestId("inqivo-form-tabs").getByRole("button", { name: "Workflows", exact: true }).click();
  const workflow = page.getByTestId("inqivo-workflow-designer");
  await workflow.getByRole("button", { name: "Execution history", exact: true }).click();
  const historyView = page.getByTestId("inqivo-workflow-history");
  const table = historyView.getByTestId("inqivo-workflow-history-table");
  await expect(table).toContainText(entry.id);
  await expect(table).toContainText("Pending");
  await capture(page, testInfo, "workflow-execution-history");
  await historyView.getByLabel("Execution status").selectOption("succeeded");
  await historyView.getByRole("button", { name: "Apply filters", exact: true }).click();
  await expect(historyView.getByTestId("inqivo-workflow-history-empty")).toBeVisible();
  await historyView.getByLabel("Execution status").selectOption("pending");
  await historyView.getByLabel("Search execution ID").fill(entry.id);
  await historyView.getByRole("button", { name: "Apply filters", exact: true }).click();
  await expect(table).toContainText(entry.id);
  await table.getByRole("button", { name: "View execution " + entry.id, exact: true }).click();
  const sidebar = page.locator("umbfy-inqivo-workflow-execution-modal");
  await expect(sidebar.getByTestId("inqivo-workflow-execution-sidebar")).toBeVisible();
  await expect(sidebar.getByTestId("inqivo-workflow-checkpoint")).toHaveCount(2);
  await expect(sidebar).toContainText("Send confirmation email");
  await expect(sidebar).toContainText("Create lead");
  await expect(sidebar).not.toContainText("workflow-visitor@example.invalid");
  await expect(sidebar.getByRole("button", { name: /retry/i })).toHaveCount(0);
  await capture(page, testInfo, "workflow-execution-sidebar");
  await sidebar.getByRole("button", { name: "Close execution", exact: true }).click();
  await expect(sidebar).toHaveCount(0);
  for (const scenario of ["readOnly", "formsOnly", "exportOnly"] as const) {
    const context = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
    try {
      const limited = await context.newPage();
      await login(limited, scenarioEditor(seed, scenario));
      expect((await management(limited, executions, "GET", undefined, workflowPath)).status).toBe(403);
      expect((await management(limited, executions + "/" + entry.id, "GET", undefined, workflowPath)).status).toBe(403);
      if (scenario === "readOnly") {
        // An existing workflow-view grant by itself does not authorize execution history.
        await limited.goto(formsViewPath + root);
        await limited.getByTestId("inqivo-form-tabs").getByRole("button", { name: "Workflows", exact: true }).click();
        await limited.getByTestId("inqivo-workflow-designer").getByRole("button", { name: "Execution history", exact: true }).click();
        const denied = limited.getByTestId("inqivo-workflow-history");
        await expect(denied.getByRole("alert")).toContainText("You do not have permission");
        await expect(denied.getByTestId("inqivo-workflow-history-table")).toHaveCount(0);
        await capture(limited, testInfo, "workflow-execution-denied");
      }
    } finally { await context.close(); }
  }
  const records = await management<{ total: number; items: Array<{ id: string }> }>(page, "/" + seed.homeKey + "?formId=" + draft.summary.id, "GET", undefined, inboxPath);
  expect(records.body?.total).toBe(1);
  expect(encoded).not.toContain(records.body!.items[0].id);
  expect((await management(page, "/" + seed.homeKey + "/" + records.body!.items[0].id + "/erase", "POST", { formId: draft.summary.id, confirmed: true }, inboxPath)).status).toBe(204);
  expect((await read()).body).toEqual({ total: 0, items: [] });
  expect((await read(executions + "/" + entry.id)).status).toBe(404);
  await historyView.getByRole("button", { name: "Refresh execution history", exact: true }).click();
  await expect(historyView.getByTestId("inqivo-workflow-history-empty")).toBeVisible();
});

test("lead management independently authorizes view, edit and confirmed privacy operations", async ({ page, browser, request }, testInfo) => {
  const seed = await readSeed();
  const leadPath = "/umbraco/management/api/v1/umbfy/inqivo/leads";
  const root = "/" + seed.homeKey;
  expect((await request.get(leadPath + "/sites", { maxRedirects: 0 })).status()).toBe(401);
  await login(page, scenarioEditor(seed, "allowed"));
  expect((await management(page, root + "/access", "GET", undefined, leadPath)).body)
    .toEqual({ canManage: true, canDelete: true, canReadSubmissions: true, crmEnabled: true });
  expect((await management(page, "/" + foreignRoot + "/access", "GET", undefined, leadPath)).status).toBe(403);
  expect((await management(page, root + "/contacts", "POST", { displayName: "Invalid", email: null, phone: null, siteRootKey: foreignRoot }, leadPath)).status).toBe(400);
  await page.goto(hubPath);
  await page.getByTestId("umbfy-navigation").locator('[data-group="umbfyInqivo"]').getByRole("link", { name: "Leads", exact: true }).click();
  const workspace = page.getByTestId("inqivo-leads");
  await expect(workspace).toBeVisible();
  await workspace.getByRole("button", { name: "Contacts", exact: true }).click();
  await workspace.getByRole("button", { name: "Create contact", exact: true }).click();
  const sidebar = page.locator("umbfy-inqivo-lead-record-modal");
  await sidebar.getByLabel("Name", { exact: true }).fill("Synthetic CRM Contact");
  await sidebar.getByLabel("Email", { exact: true }).fill("synthetic-crm@example.invalid");
  await sidebar.getByRole("button", { name: "Save", exact: true }).click();
  await expect(sidebar).toHaveCount(0);
  await expect(workspace.getByRole("button", { name: "Synthetic CRM Contact", exact: true })).toBeVisible();
  await workspace.getByRole("button", { name: "Synthetic CRM Contact", exact: true }).click();
  await expect(sidebar.getByLabel("Email", { exact: true })).toHaveValue("synthetic-crm@example.invalid");
  await capture(page, testInfo, "inqivo-contact-sidebar");
  await sidebar.getByRole("button", { name: "Close", exact: true }).click();
  await expect(sidebar).toHaveCount(0);
  await workspace.getByRole("button", { name: "Leads", exact: true }).click();
  await workspace.getByRole("button", { name: "Create lead", exact: true }).click();
  await sidebar.getByLabel("Name", { exact: true }).fill("Synthetic CRM Opportunity");
  await sidebar.getByLabel("Contact", { exact: true }).selectOption({ label: "Synthetic CRM Contact" });
  await sidebar.getByRole("button", { name: "Save", exact: true }).click();
  await expect(sidebar).toHaveCount(0);
  await workspace.getByRole("button", { name: "Synthetic CRM Opportunity", exact: true }).click();
  await sidebar.getByLabel("Status", { exact: true }).selectOption("qualified");
  await sidebar.getByRole("button", { name: "Save", exact: true }).click();
  await page.locator("umb-confirm-modal").getByRole("button", { name: "Change status", exact: true }).click();
  await expect(sidebar).toHaveCount(0);
  await expect(workspace.getByRole("row", { name: /Synthetic CRM Opportunity/ })).toContainText("Qualified");
  await capture(page, testInfo, "inqivo-leads-list");
  await workspace.getByRole("button", { name: "Synthetic CRM Opportunity", exact: true }).click();
  await expect(sidebar).toContainText("Status changed to Qualified");
  await capture(page, testInfo, "inqivo-lead-activity-sidebar");
  const assignees = await management<{ items: Array<{ key: string; displayName: string }> }>(page,
    root + "/assignees/search", "POST", { search: "" }, leadPath);
  expect(assignees.status).toBe(200);
  const eligible = assignees.body!.items;
  const self = seed.inqivoEditors!.allowed.key;
  expect(eligible.some(user => user.key.toLowerCase() === self.toLowerCase())).toBe(true);
  expect(eligible.some(user => user.key.toLowerCase() === seed.inqivoEditors!.administrator.key.toLowerCase())).toBe(true);
  expect(eligible.some(user => user.key.toLowerCase() === seed.inqivoEditors!.readOnly.key.toLowerCase())).toBe(false);
  await sidebar.getByRole("button", { name: "Select assignee", exact: true }).click();
  const picker = page.getByTestId("inqivo-lead-assignee-picker");
  await expect(picker.locator("uui-ref-node-user").first()).toBeVisible();
  await capture(page, testInfo, "inqivo-lead-assignee-picker");
  await page.locator("umbfy-inqivo-lead-assignee-modal").getByRole("button", { name: "Cancel user selection", exact: true }).click();
  await expect(picker).toHaveCount(0);
  const due = new Date(Date.now() + 86400_000 * 2).toISOString().slice(0, 10);
  await sidebar.getByLabel("Follow-up date (UTC)", { exact: true }).fill(due);
  await sidebar.getByRole("button", { name: "Save follow-up date", exact: true }).click();
  await page.locator("umb-confirm-modal").getByRole("button", { name: "Save date", exact: true }).click();
  await expect(sidebar).toContainText("Follow-up date changed");
  await sidebar.getByLabel("New note", { exact: true }).fill("Synthetic follow-up note");
  await sidebar.getByRole("button", { name: "Add note", exact: true }).click();
  await expect(sidebar).toContainText("Internal note added");
  await expect(sidebar).toContainText("Synthetic follow-up note");
  await capture(page, testInfo, "inqivo-lead-follow-up-notes");
  await sidebar.getByRole("button", { name: "Close", exact: true }).click();
  await expect(sidebar).toHaveCount(0);

  const search = { page: 1, pageSize: 20, search: "Synthetic CRM Opportunity", status: "qualified" };
  const list = await management<{ total: number; items: Array<{ id: string; revision: number; contactId: string }> }>(page,
    root + "/opportunities/search", "POST", search, leadPath);
  expect(list.body?.total).toBe(1);
  let lead = list.body!.items[0];
  const leadUrl = root + "/opportunities/" + lead.id;
  expect((await management(page, leadUrl + "/assignment", "POST",
    { userKey: seed.inqivoEditors!.readOnly.key, expectedRevision: lead.revision, confirmed: true }, leadPath)).status).toBe(400);
  const assigned = await management<typeof lead>(page, leadUrl + "/assignment", "POST",
    { userKey: self, expectedRevision: lead.revision, confirmed: true }, leadPath);
  expect(assigned.status).toBe(200);
  lead = assigned.body!;
  const owner = await management<{ assigneeKey: string; followUpDate: string }>(page, leadUrl + "/work", "GET", undefined, leadPath);
  expect(owner.body?.assigneeKey.toLowerCase()).toBe(self.toLowerCase());
  expect(owner.body?.followUpDate).toBe(due);
  const mine = await management<{ total: number }>(page, root + "/opportunities/search", "POST", { ...search, workFilter: "mine" }, leadPath);
  expect(mine.body?.total).toBe(1);
  const upcoming = await management<{ total: number }>(page, root + "/opportunities/search", "POST", { ...search, workFilter: "upcoming" }, leadPath);
  expect(upcoming.body?.total).toBe(1);
  const notes = await management<{ items: Array<{ id: string; body: string }> }>(page, leadUrl + "/notes", "GET", undefined, leadPath);
  expect(notes.body!.items).toHaveLength(1);
  const note = notes.body!.items[0];
  const contact = await management<{ updatedUtc: string; email: string }>(page, root + "/contacts/" + lead.contactId, "GET", undefined, leadPath);
  expect(contact.body?.email).toBe("synthetic-crm@example.invalid");
  expect((await management(page, root + "/contacts/" + lead.contactId + "/erase", "POST",
    { expectedUpdatedUtc: contact.body!.updatedUtc, confirmed: true }, leadPath)).status).toBe(409);
  expect((await management(page, root + "/opportunities/" + lead.id + "/erase", "POST",
    { expectedRevision: lead.revision, confirmed: false }, leadPath)).status).toBe(400);

  for (const scenario of ["readOnly", "formsOnly", "exportOnly"] as const) {
    const context = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
    try {
      const limited = await context.newPage();
      await login(limited, scenarioEditor(seed, scenario));
      const grants = await management(limited, root + "/access", "GET", undefined, leadPath);
      if (scenario === "exportOnly") {
        expect(grants.status).toBe(403); // Management configuration alone does not grant view.
      } else {
        expect(grants.body).toEqual({ canManage: false, canDelete: scenario === "formsOnly", canReadSubmissions: scenario === "readOnly", crmEnabled: true });
        expect((await management(limited, root + "/opportunities/" + lead.id, "GET", undefined, leadPath)).status).toBe(200);
        expect((await management(limited, root + "/opportunities/" + lead.id + "/submissions", "GET", undefined, leadPath)).status)
          .toBe(scenario === "readOnly" ? 200 : 403);
        expect((await management(limited, root + "/opportunities/" + lead.id + "/update", "POST",
          { displayName: "Unauthorized", contactId: null, status: "lost", expectedRevision: lead.revision }, leadPath)).status).toBe(403);
        expect((await management(limited, leadUrl + "/notes", "GET", undefined, leadPath)).status).toBe(200);
        expect((await management(limited, leadUrl + "/notes", "POST", { body: "Denied", expectedRevision: lead.revision }, leadPath)).status).toBe(403);
        expect((await management(limited, root + "/assignees/search", "POST", { search: "" }, leadPath)).status).toBe(403);
        expect((await management(limited, root + "/erasure-history", "GET", undefined, leadPath)).status).toBe(scenario === "formsOnly" ? 200 : 403);
        expect((await management(limited, root + "/privacy/lookup", "POST", { recordId: lead.id, email: null }, leadPath)).status).toBe(scenario === "formsOnly" ? 200 : 403);
        if (scenario === "readOnly") expect((await management(limited, leadUrl + "/notes/" + note.id + "/erase", "POST",
          { expectedRevision: lead.revision, confirmed: true }, leadPath)).status).toBe(403);
        if (scenario === "readOnly") expect((await management(limited, root + "/opportunities/" + lead.id + "/erase", "POST",
          { expectedRevision: lead.revision, confirmed: true }, leadPath)).status).toBe(403);
      }
    } finally { await context.close(); }
  }

  await workspace.getByRole("button", { name: "Synthetic CRM Opportunity", exact: true }).click();
  await expect(sidebar).toContainText("Synthetic follow-up note");
  await sidebar.getByRole("button", { name: "Delete note", exact: true }).click();
  await page.locator("umb-confirm-modal").getByRole("button", { name: "Delete note", exact: true }).click();
  await expect(sidebar).toContainText("Internal note deleted");
  await expect(sidebar).not.toContainText("Synthetic follow-up note");
  await sidebar.getByRole("button", { name: "Delete record", exact: true }).click();
  const confirmation = page.locator("umb-confirm-modal");
  await expect(confirmation).toContainText("original submissions are preserved");
  await confirmation.getByRole("button", { name: "Permanently delete", exact: true }).click();
  await expect(sidebar).toHaveCount(0);
  await expect(workspace.getByRole("button", { name: "Synthetic CRM Opportunity", exact: true })).toHaveCount(0);
  expect((await management(page, root + "/contacts/" + lead.contactId, "GET", undefined, leadPath)).status).toBe(200);
  expect((await management(page, root + "/contacts/" + lead.contactId + "/erase", "POST",
    { expectedUpdatedUtc: contact.body!.updatedUtc, confirmed: true }, leadPath)).status).toBe(204);
  const emptyPrivacy = await management<{ items: unknown[] }>(page, root + "/privacy/lookup", "POST", { recordId: lead.id, email: null }, leadPath);
  expect(emptyPrivacy.status).toBe(200);
  expect(emptyPrivacy.body).toEqual({ items: [], truncated: false });
  const audit = await management<{ items: Array<{ kind: string }> }>(page, root + "/erasure-history", "GET", undefined, leadPath);
  expect(audit.body!.items.map(item => item.kind)).toEqual(expect.arrayContaining(["lead", "contact", "note"]));
  expect(JSON.stringify(audit.body)).not.toContain("Synthetic");
  await workspace.getByRole("button", { name: "Deletion history", exact: true }).click();
  await expect(workspace).toContainText("Note deleted");
  await capture(page, testInfo, "inqivo-lead-deletion-history");
});


test("native content editor selects published forms without Inqivo management permissions", async ({ page, browser, request }, testInfo) => {
  const seed = await readSeed();
  const pickerPath = "/umbraco/management/api/v1/umbfy/inqivo/form-picker";
  const publishedName = "Picker proof — published";
  await login(page, scenarioEditor(seed, "allowed"));
  const created = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: publishedName, templateKey: "contact" });
  expect(created.status).toBe(201);
  const id = created.body!.summary.id, formPath = "/" + seed.homeKey + "/" + id;
  expect((await management(page, formPath + "/publish", "POST", { expectedRevision: 1 })).status).toBe(200);
  expect((await management(page, formPath, "PUT", { expectedRevision: 2, displayName: "Picker proof — unpublished rename", definition: created.body!.definition })).status).toBe(200);
  expect((await management(page, "/" + seed.homeKey, "POST", { displayName: "Picker proof — draft only", templateKey: "blank" })).status).toBe(201);

  const search = { documentKey: seed.articleKey, parentKey: null, search: "Picker proof", page: 1, pageSize: 20 };
  expect((await request.post(pickerPath + "/search", { data: search, maxRedirects: 0 })).status()).toBe(401);
  const editorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL, viewport: { width: 1440, height: 900 } });
  const visitorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL, viewport: { width: 1440, height: 900 } });
  try {
    const editor = await editorContext.newPage();
    await login(editor, scenarioEditor(seed, "denied"));
    const available = await management(editor, "/search", "POST", search, pickerPath);
    expect(available.status).toBe(200);
    expect(available.cacheControl).toContain("no-store");
    expect(available.body).toEqual({ items: [{ id, displayName: publishedName }], hasMore: false });
    expect((await management(editor, "/search", "POST", { ...search, documentKey: foreignRoot }, pickerPath)).status).toBe(403);
    expect((await management(editor, "/search", "POST", { ...search, siteRootKey: seed.homeKey }, pickerPath)).status).toBe(400);
    expect((await management(editor, "/search", "POST", { ...search, documentKey: null, parentKey: seed.homeKey }, pickerPath)).status).toBe(200);
    expect((await management(editor, "/resolve", "POST", { documentKey: seed.articleKey, parentKey: null, formId: "00000000-0000-0000-0000-000000000001" }, pickerPath)).status).toBe(404);
    expect((await management(editor, "/sites")).status).toBe(403);
    expect((await management(editor, "/sites", "GET", undefined, inboxPath)).status).toBe(403);

    await openDocument(editor, seed.articleKey);
    const picker = (alias: string) => editor.locator('[data-mark="property:' + alias + '"]').getByTestId("inqivo-form-picker");
    const sidebar = editor.getByTestId("inqivo-form-picker-sidebar");
    for (const alias of ["inqivoForm", "inqivoFormSecondary"]) {
      const property = picker(alias);
      await property.getByRole("button", { name: "Select form", exact: true }).click();
      await expect(sidebar).toBeVisible();
      await sidebar.getByRole("searchbox", { name: "Search published forms" }).fill("Picker proof");
      await expect(sidebar).not.toContainText("No available published forms");
      await sidebar.getByRole("button", { name: "Search", exact: true }).click();
      const choice = sidebar.getByRole("button", { name: publishedName, exact: true });
      await expect(choice).toBeVisible();
      await expect(sidebar).not.toContainText("unpublished rename");
      await expect(sidebar).not.toContainText("draft only");
      await choice.click();
      if (alias === "inqivoForm") await capture(editor, testInfo, "inqivo-native-form-picker-sidebar");
      await editor.getByRole("button", { name: "Choose form", exact: true }).click();
      await expect(sidebar).toHaveCount(0);
      await expect(property).toContainText(publishedName);
    }
    await capture(editor, testInfo, "inqivo-native-form-picker-selected");
    const publish = editor.getByRole("button", { name: /save and publish/i });
    await expect(publish).toBeEnabled();
    await publish.click();

    const visitor = await visitorContext.newPage();
    const url = "/ci-article/";
    const regions = visitor.locator(".inqivo-form");
    await expect.poll(async () => {
      await visitor.goto(url);
      return regions.count();
    }, { timeout: 30_000 }).toBe(2);
    const response = await visitor.goto(url);
    expect(response?.headers()["cache-control"]).toContain("no-store");
    await expect(regions.getByRole("heading", { name: publishedName })).toHaveCount(2);
    const names = await regions.getByLabel("Name", { exact: false }).evaluateAll(nodes => nodes.map(node => node.id));
    expect(names).toHaveLength(2);
    expect(names[0]).not.toEqual(names[1]);
    await capture(visitor, testInfo, "inqivo-native-picker-public-placement");
    const second = regions.nth(1);
    await second.getByLabel("Name", { exact: false }).fill("Picker CI Example");
    await second.getByLabel("Email", { exact: false }).fill("picker-ci@example.invalid");
    await second.getByLabel("Message", { exact: false }).fill("Synthetic picker placement test");
    await Promise.all([visitor.waitForNavigation(), second.locator("button[type=submit]").click()]);
    await expect(second.getByRole("status")).toBeVisible();
    await expect(regions.nth(0).locator("form")).toBeVisible();

    await openDocument(editor, seed.articleKey);
    await expect(picker("inqivoForm")).toContainText(publishedName);
    await expect(picker("inqivoFormSecondary")).toContainText(publishedName);
    expect((await management(page, formPath + "/archive", "POST", { expectedRevision: 3 })).status).toBe(200);
    await visitor.goto(url);
    await expect(regions).toHaveCount(0);
    await openDocument(editor, seed.articleKey);
    await expect(picker("inqivoForm")).toContainText("Unavailable form");
    await picker("inqivoForm").getByRole("button", { name: "Remove form", exact: true }).click();
    await editor.locator("umb-confirm-modal").getByRole("button", { name: "Remove selection", exact: true }).click();
    await expect(picker("inqivoForm")).toContainText("No form selected");
    await capture(editor, testInfo, "inqivo-native-picker-unavailable");
  } finally {
    await editorContext.close();
    await visitorContext.close();
  }
});


test("Starter Kit grid uses native Inqivo picker and secure published renderer", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  const publishedName = "Grid placement proof";
  await login(page, scenarioEditor(seed, "allowed"));
  const created = await management<FormDraft>(page, "/" + seed.homeKey, "POST", { displayName: publishedName, templateKey: "contact" });
  expect(created.status).toBe(201);
  const formPath = "/" + seed.homeKey + "/" + created.body!.summary.id;
  expect((await management(page, formPath + "/publish", "POST", { expectedRevision: 1 })).status).toBe(200);
  const editorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL, viewport: { width: 1440, height: 900 } });
  const visitorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL, viewport: { width: 1440, height: 900 } });
  try {
    const editor = await editorContext.newPage();
    editor.setDefaultTimeout(15_000);
    await login(editor, scenarioEditor(seed, "denied"));
    await openDocument(editor, seed.articleKey);
    const grid = editor.locator('[data-mark="property:inqivoBlocks"]');
    await expect(grid).toBeVisible();
    const blocks = grid.locator("umb-block-grid-entry");
    await expect(blocks).toHaveCount(2);
    await capture(editor, testInfo, "inqivo-starterkit-grid-before-edit");
    for (let index = 0; index < 2; index++) {
      const nativeBlock = blocks.nth(index).locator("umb-ref-grid-block");
      await expect(nativeBlock).toBeVisible();
      // Click the native block's visible label surface. Do not rely on UUI's private shadow DOM.
      await nativeBlock.click({ position: { x: 50, y: 20 }, timeout: 15_000 });
      const workspace = editor.locator("umb-block-workspace-editor");
      const property = workspace.getByTestId("inqivo-form-picker");
      await expect(property).toBeVisible();
      if (index === 0) await capture(editor, testInfo, "inqivo-starterkit-block-before-selection");
      const select = property.getByRole("button", { name: "Select form", exact: true });
      await expect(select).toBeEnabled();
      await select.click();
      const sidebar = editor.getByTestId("inqivo-form-picker-sidebar");
      await expect(sidebar).toBeVisible();
      await sidebar.getByRole("searchbox", { name: "Search published forms" }).fill(publishedName);
      await sidebar.getByRole("button", { name: "Search", exact: true }).click();
      await sidebar.getByRole("button", { name: publishedName, exact: true }).click();
      await editor.getByRole("button", { name: "Choose form", exact: true }).click();
      await expect(property).toContainText(publishedName);
      if (index === 0) await capture(editor, testInfo, "inqivo-starterkit-block-editor");
      await workspace.getByRole("button", { name: "Update", exact: true }).click();
      await expect(workspace).toHaveCount(0);
    }
    await editor.getByRole("button", { name: /save and publish/i }).click();

    const visitor = await visitorContext.newPage();
    visitor.setDefaultTimeout(15_000);
    const regions = visitor.locator(".umbfy-inqivo-form__body .inqivo-form");
    await expect.poll(async () => {
      await visitor.goto("/ci-article/");
      return regions.count();
    }, { timeout: 30_000 }).toBe(2);
    const response = await visitor.goto("/ci-article/");
    expect(response?.headers()["cache-control"]).toContain("no-store");
    await expect(regions.getByRole("heading", { name: publishedName })).toHaveCount(2);
    const ids = await regions.getByLabel("Name", { exact: false }).evaluateAll(nodes => nodes.map(node => node.id));
    expect(ids).toHaveLength(2);
    expect(ids[0]).not.toEqual(ids[1]);
    await capture(visitor, testInfo, "inqivo-starterkit-public-blocks");
    const second = regions.nth(1);
    await second.getByLabel("Name", { exact: false }).fill("Grid CI Example");
    await second.getByLabel("Email", { exact: false }).fill("grid-ci@example.invalid");
    await second.getByLabel("Message", { exact: false }).fill("Synthetic grid placement test");
    await Promise.all([visitor.waitForNavigation(), second.locator("button[type=submit]").click()]);
    await expect(second.getByRole("status")).toBeVisible();
    await expect(regions.nth(0).locator("form")).toBeVisible();
    expect((await management(page, formPath + "/archive", "POST", { expectedRevision: 2 })).status).toBe(200);
    await visitor.goto("/ci-article/");
    await expect(regions).toHaveCount(0);
    await expect(visitor.locator(".umbfy-inqivo-form__body")).toHaveCount(0);
  } finally {
    // Preserve the actual assertion/action error even if Playwright closes the browser on timeout.
    await Promise.allSettled([editorContext.close(), visitorContext.close()]);
  }
});

test("analytics dashboard uses live counts, date range and authorized site scope", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  await login(page, scenarioEditor(seed, "allowed"));
  const sites = await management(page, "/sites", "GET", undefined, analyticsPath);
  expect(sites.status).toBe(200);
  expect(sites.cacheControl).toContain("no-store");
  expect(sites.body).toEqual({ total: 1, items: [{ key: seed.homeKey, name: seed.homeName }] });
  const root = "/" + seed.homeKey;
  expect((await management(page, "/" + foreignRoot + analyticsQuery(), "GET", undefined, analyticsPath)).status).toBe(403);
  expect((await management(page, "/" + seed.articleKey + analyticsQuery(), "GET", undefined, analyticsPath)).status).toBe(403);
  expect((await management(page, root + "?from=2000-01-01&before=2020-01-01", "GET", undefined, analyticsPath)).status).toBe(400);

  const created = await management<FormDraft>(page, root, "POST", { displayName: "Analytics sample", templateKey: "contact" });
  expect(created.status).toBe(201);
  const draft = created.body!;
  expect((await management(page, root + "/" + draft.summary.id + "/publish", "POST", { expectedRevision: 1 })).status).toBe(200);
  const visitorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const visitor = await visitorContext.newPage();
    await visitor.goto("/ci-article/?inqivoForm=" + draft.summary.id);
    const region = visitor.locator(".inqivo-form");
    await region.getByLabel("Name", { exact: false }).fill("Synthetic Analytics Visitor");
    await region.getByLabel("Email", { exact: false }).fill("analytics-visitor@example.invalid");
    await region.getByLabel("Message", { exact: false }).fill("Synthetic private analytics message");
    const accepted = await Promise.all([visitor.waitForNavigation(), region.getByRole("button", { name: draft.definition.submitLabel, exact: true }).click()]);
    expect(accepted[0]?.status()).toBe(200);
    await expect(region.getByRole("status")).toContainText(draft.definition.successMessage);
  } finally { await visitorContext.close(); }

  const read = await management<{ submissions: { total: number; days: Array<{ date: string; count: number }> }; leads: unknown; workflows: unknown }>(page, root + analyticsQuery(), "GET", undefined, analyticsPath);
  expect(read.status).toBe(200);
  expect(read.cacheControl).toContain("no-store");
  expect(read.body?.submissions.total).toBeGreaterThanOrEqual(1);
  expect(read.body?.submissions.days).toHaveLength(7);
  expect(read.body?.leads).toBeTruthy();
  expect(read.body?.workflows).toBeTruthy();
  const encoded = JSON.stringify(read.body);
  for (const forbidden of ["analytics-visitor@example.invalid", "Synthetic Analytics Visitor", "Synthetic private analytics message", "submissionId", "valuesJson", "leaseToken", "contactId"]) expect(encoded).not.toContain(forbidden);

  await page.goto(hubPath);
  const nav = page.getByTestId("umbfy-navigation").locator('[data-group="umbfyInqivo"]').getByRole("link", { name: "Analytics", exact: true });
  await expect(nav).toHaveAttribute("href", analyticsViewPath);
  await nav.click();
  const dashboard = page.getByTestId("inqivo-analytics");
  await expect(dashboard.getByTestId("inqivo-analytics-submissions")).toBeVisible();
  await expect(dashboard.getByTestId("inqivo-analytics-leads")).toBeVisible();
  await expect(dashboard.getByTestId("inqivo-analytics-workflows")).toBeVisible();
  const refreshed = page.waitForResponse(response => new URL(response.url()).pathname === analyticsPath + root && response.request().method() === "GET");
  await dashboard.getByRole("button", { name: "Last 7 days", exact: true }).click();
  expect((await refreshed).status()).toBe(200);
  const submissions = dashboard.getByTestId("inqivo-analytics-submissions");
  await expect(submissions.getByRole("img")).toBeVisible();
  await submissions.getByText("Daily counts", { exact: true }).click();
  await expect(submissions.getByRole("row")).toHaveCount(8);
  await submissions.getByText("Daily counts", { exact: true }).click();
  await expectFullWidth(page, dashboard);
  await capture(page, testInfo, "analytics-dashboard");
  const summaryRoute = (url: URL) => url.pathname === analyticsPath + root;
  await page.route(summaryRoute, route => route.fulfill({ status: 403, body: "private diagnostic" }));
  await dashboard.getByRole("button", { name: "Last 30 days", exact: true }).click();
  await expect(dashboard.getByRole("alert")).toContainText("You do not have access");
  await expect(dashboard.getByTestId("inqivo-analytics-submissions")).toHaveCount(0);
  await expect(dashboard.getByTestId("inqivo-analytics-leads")).toHaveCount(0);
  await expect(dashboard.getByTestId("inqivo-analytics-workflows")).toHaveCount(0);
  await page.unroute(summaryRoute);
});
