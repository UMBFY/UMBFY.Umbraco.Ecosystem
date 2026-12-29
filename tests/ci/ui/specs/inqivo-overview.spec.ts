import { test, expect, type Page, type Locator } from "@playwright/test";
import { login, readRememberedBearer } from "../helpers/backoffice.js";
import { capture, readSeed, type SeedManifest } from "../helpers/evidence.js";

const formsPath = "/umbraco/management/api/v1/umbfy/inqivo/forms";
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

function scenarioEditor(seed: SeedManifest, scenario: "allowed" | "denied") {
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
  expect(Object.keys(seed.inqivoEditors ?? {}).sort()).toEqual(["allowed", "denied"]);
  const version = seed.packages.find(p => p.id === packageId)?.version.split("+")[0];
  expect(version).toBe("0.1.0-alpha.1");
  const manifest = await request.get("/App_Plugins/UMBFY.Inqivo/umbraco-package.json");
  expect(manifest.status()).toBe(200);
  expect(await manifest.json()).toMatchObject({ id: packageId, version });
  expect((await request.get("/App_Plugins/UMBFY.Inqivo/umbfy-inqivo.js")).status()).toBe(200);
  const anonymous = await request.get(statusPath, { maxRedirects: 0 });
  expect(anonymous.status(), "anonymous requests must not read package metadata").toBe(401);
  expect((await request.get(formsPath + "/sites", { maxRedirects: 0 })).status()).toBe(401);
  expect((await request.post(formsPath + "/" + seed.homeKey, { data: { displayName: "Anonymous", templateKey: "blank" }, maxRedirects: 0 })).status()).toBe(401);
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

async function management<T = unknown>(page: Page, path: string, method = "GET", body?: object) {
  const token = readRememberedBearer(page);
  if (!token) throw new Error("No backoffice access token handle captured.");
  return page.evaluate(async ({ path, token, method, body }) => {
    const response = await fetch(path, {
      method, headers: { Authorization: "Bearer " + token, Accept: "application/json", ...(body ? { "Content-Type": "application/json" } : {}) },
      credentials: "include", cache: "no-store", body: body ? JSON.stringify(body) : undefined,
    });
    return { status: response.status, cacheControl: response.headers.get("cache-control"), body: response.ok ? await response.json() as T : null };
  }, { path: formsPath + path, token, method, body });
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
  await forms.getByRole("button", { name: "Edit form Studio demo", exact: true }).click();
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
  page.once("dialog", dialog => dialog.dismiss());
  await editor.getByRole("button", { name: /Back to forms/ }).click();
  await expect(editor).toBeVisible();
  await expect(editor.getByTestId("inqivo-unsaved")).toBeVisible();

  const savedResponse = page.waitForResponse(r => new URL(r.url()).pathname === formsPath + base && r.request().method() === "PUT");
  await editor.locator('uui-button[label="Save draft"]').click();
  const saved = await savedResponse;
  expect(saved.status()).toBe(200);
  const savedDraft = await saved.json() as FormDraft;
  expect(savedDraft.summary.revision).toBe(2);
  expect(savedDraft.definition.fields.map(field => field.label)).toEqual(["Enquiry type", "Full name", "Email address"]);
  await expect(editor.getByTestId("inqivo-unsaved")).toHaveCount(0);
  await editor.locator('uui-button[label="Publish"]').click();
  await expect(editor.getByTestId("inqivo-publish-confirm")).toBeVisible();
  const publishedResponse = page.waitForResponse(r => new URL(r.url()).pathname === formsPath + base + "/publish" && r.request().method() === "POST");
  await editor.locator('uui-button[label="Confirm publish"]').click();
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
  page.once("dialog", dialog => dialog.accept());
  await editor.locator('uui-button[label="Reload latest draft"]').click();
  await expect(cards.first()).toContainText("Enquiry type");
  await expect(editor).toContainText("Revision 4");
  await editor.getByRole("button", { name: /Back to forms/ }).click();
  expect((await management(page, base + "/archive", "POST", { expectedRevision: 4 })).status).toBe(200);
  await forms.locator('uui-button[label="Refresh forms"]').click();
  await forms.getByRole("button", { name: "View form Studio demo", exact: true }).click();
  await expect(editor).toContainText("The saved definition is read-only");
  await expect(editor.getByRole("button", { name: "Add Short text", exact: true })).toBeDisabled();
  await capture(page, testInfo, "form-studio-archived");
});
