import { execFile } from "node:child_process";
import { resolve } from "node:path";
import { promisify } from "node:util";
import { expect, test, type Page } from "@playwright/test";
import { login, readRememberedBearer } from "../helpers/backoffice.js";
import { readSeed } from "../helpers/evidence.js";

const run = promisify(execFile);
const api = "/umbraco/management/api/v1/umbfy/inqivo";
interface Definition {
  submitLabel: string;
  successMessage: string;
  fields: Array<{ id: string; kind: string; label: string }>;
}
interface Draft {
  summary: { id: string; revision: number; publishedVersionNumber?: number };
  definition: Definition;
}
interface Inbox {
  total: number;
  items: Array<{ id: string; formId: string; versionNumber: number }>;
}

async function management<T>(page: Page, path: string, method = "GET", body?: object) {
  const token = readRememberedBearer(page);
  if (!token) throw new Error("No disposable backoffice access token handle captured.");
  return page.evaluate(async ({ path, token, method, body }) => {
    const response = await fetch(path, {
      method, credentials: "include", cache: "no-store",
      headers: { Authorization: "Bearer " + token, Accept: "application/json", ...(body ? { "Content-Type": "application/json" } : {}) },
      body: body ? JSON.stringify(body) : undefined,
    });
    return { status: response.status, cacheControl: response.headers.get("cache-control"), body: response.ok ? await response.json() as T : null };
  }, { path: api + path, token, method, body });
}

test("published host restart preserves the form, protected requests and idempotent records", async ({ page, browser, request }) => {
  if (process.env.UMBFY_CI_DISPOSABLE !== "true" || process.env.UMBFY__Inqivo__WorkflowProcessor__Enabled !== "false"
      || !process.env.UMBFY_CI_INQIVO_WORKSPACE) throw new Error("An owned, delivery-disabled deployment fixture is required.");
  const seed = await readSeed();
  expect(seed.hostKind).toBe("validation-host-project-reference");
  expect(seed.umbracoChannel).toBe(process.env.UMBFY_CI_UMBRACO_CHANNEL);
  const editor = seed.inqivoEditors?.allowed;
  const password = process.env.UMBFY_CI_INQIVO_EDITOR_PASSWORD;
  if (!editor || !password) throw new Error("The scoped disposable Inqivo editor is required.");
  const credentials = { email: editor.email, password };
  await login(page, credentials);
  const created = await management<Draft>(page, "/forms/" + seed.homeKey, "POST", {
    displayName: "Deployment restart smoke", templateKey: "contact",
  });
  expect(created.status).toBe(201);
  const draft = created.body!;
  const root = "/forms/" + seed.homeKey + "/" + draft.summary.id;
  const publication = await management<Draft>(page, root + "/publish", "POST", { expectedRevision: draft.summary.revision });
  expect(publication.status).toBe(200);
  expect(publication.body?.summary.publishedVersionNumber).toBe(1);
  const success = draft.definition.successMessage;
  expect(success.length).toBeGreaterThan(0);
  const url = "/ci-article/?inqivoForm=" + draft.summary.id;
  const inbox = "/submissions/" + seed.homeKey + "?formId=" + draft.summary.id;

  const visitorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const visitor = await visitorContext.newPage();
    const region = visitor.locator(".inqivo-form");
    const form = region.locator("form");
    const prepare = async (name: string) => {
      const response = await visitor.goto(url);
      expect(response?.status()).toBe(200);
      expect(response?.headers()["cache-control"]).toContain("no-store");
      await expect(region.getByRole("heading", { name: "Deployment restart smoke" })).toBeVisible();
      await region.getByLabel("Name", { exact: false }).fill(name);
      await region.getByLabel("Email", { exact: false }).fill("restart@example.invalid");
      await region.getByLabel("Message", { exact: false }).fill("Synthetic deployment check.");
      // Do not write the native route/context/antiforgery inputs to disk or log them.
      return form.evaluate(node => Array.from(new FormData(node as HTMLFormElement).entries(), ([key, value]) => [key, String(value)] as [string, string]));
    };
    const post = async (entries: [string, string][]) => {
      const result = await visitorContext.request.post(url, {
        data: new URLSearchParams(entries).toString(), maxRedirects: 0,
        headers: { "content-type": "application/x-www-form-urlencoded" },
      });
      try {
        expect(result.status()).toBe(200);
        expect(result.headers()["cache-control"]).toContain("no-store");
        expect((await result.text()).includes(success)).toBe(true);
      } finally { await result.dispose(); }
    };
    const accepted = await prepare("Before restart");
    await post(accepted);
    const before = await management<Inbox>(page, inbox);
    expect(before.status).toBe(200);
    expect(before.body?.total).toBe(1);
    const retained = before.body!.items[0].id;
    const pending = await prepare("After restart");

    // Both visitors' protected native request inputs remain in memory during an actual process recycle.
    try {
      await run("pwsh", ["-NoProfile", "-NonInteractive", "-File", resolve(process.cwd(), "../../../scripts/ci/Restart-InqivoDisposableHost.ps1")], {
        timeout: 240_000, windowsHide: true,
      });
    } catch {
      throw new Error("The owned published host did not restart successfully. See the redacted restart host logs.");
    }
    expect((await readSeed()).homeKey).toBe(seed.homeKey);
    expect((await request.get("/App_Plugins/UMBFY.Inqivo/umbraco-package.json")).status()).toBe(200);
    expect((await request.get("/App_Plugins/UMBFY.Inqivo/umbfy-inqivo.js")).status()).toBe(200);
    expect((await request.get("/App_Plugins/UMBFY.Inqivo/public-form.css")).status()).toBe(200);
    expect((await request.get(api + "/status", { maxRedirects: 0 })).status()).toBe(401);

    // Equivalent replay must return success without inserting again; an unsubmitted pre-restart form must still work.
    await post(accepted);
    await post(pending);
    await post(pending);

    const adminContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
    try {
      const freshAdmin = await adminContext.newPage();
      await login(freshAdmin, credentials);
      const recovered = await management<Draft>(freshAdmin, root);
      expect(recovered.status).toBe(200);
      expect(recovered.body?.summary.publishedVersionNumber).toBe(1);
      expect(recovered.cacheControl).toContain("no-store");
      const after = await management<Inbox>(freshAdmin, inbox);
      expect(after.status).toBe(200);
      expect(after.cacheControl).toContain("no-store");
      expect(after.body?.total).toBe(2);
      expect(after.body?.items.some(row => row.id === retained)).toBe(true);
      expect(after.body?.items.every(row => row.formId === draft.summary.id && row.versionNumber === 1)).toBe(true);
    } finally { await adminContext.close(); }
  } finally { await visitorContext.close(); }
});
