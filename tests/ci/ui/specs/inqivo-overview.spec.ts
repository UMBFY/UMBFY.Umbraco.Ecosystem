import { test, expect, type Page } from "@playwright/test";
import { login, readRememberedBearer } from "../helpers/backoffice.js";
import { capture, readSeed, type SeedManifest } from "../helpers/evidence.js";

const statusPath = "/umbraco/management/api/v1/umbfy/inqivo/status";
const hubPath = "/umbraco/section/umbfy";
const overviewPath = hubPath + "/inqivo/view/overview";
const legacyOverviewPath = "/umbraco/section/inqivo/view/overview";
const packageId = "UMBFY.Umbraco.Inqivo";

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
