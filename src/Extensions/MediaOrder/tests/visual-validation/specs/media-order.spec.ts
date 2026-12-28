import { expect, test, type Page, type Request } from "@playwright/test";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const screenshotDir = path.resolve(
  path.dirname(fileURLToPath(import.meta.url)),
  "../../../../artifacts/visual-validation/MediaOrder/screenshots",
);

const credentials = {
  email: process.env.UMBFY_BACKOFFICE_USER,
  password: process.env.UMBFY_BACKOFFICE_PASSWORD,
};

test.describe.configure({ mode: "serial" });

test.beforeAll(() => {
  fs.mkdirSync(screenshotDir, { recursive: true });
});

async function login(page: Page) {
  await page.goto("/umbraco");
  await page.waitForLoadState("domcontentloaded");

  const email = page.getByLabel(/email|username/i).first();
  if (await email.isVisible({ timeout: 10_000 }).catch(() => false)) {
    await email.fill(credentials.email!);
    await page.getByLabel(/password/i).first().fill(credentials.password!);
    await page.getByRole("button", { name: /login|log in|sign in/i }).first().click();
  }

  await page.waitForURL(/\/umbraco/i, { timeout: 90_000 });
}

async function openMedia(page: Page) {
  await page.goto("/umbraco/section/media");
  await expect(page.getByLabel("Media sort options")).toBeVisible({ timeout: 90_000 });
}

function isMediaCollectionRequest(request: Request): boolean {
  return /\/umbraco\/management\/api\/v1\/collection\/media/i.test(request.url());
}

async function waitForCollectionSort(page: Page, orderBy: string, orderDirection: string) {
  await page.waitForRequest((request) => {
    if (!isMediaCollectionRequest(request) || request.method() !== "GET") {
      return false;
    }

    const url = new URL(request.url());
    return (
      url.searchParams.get("orderBy") === orderBy &&
      url.searchParams.get("orderDirection")?.toLowerCase() === orderDirection
    );
  });
}

async function selectField(page: Page, label: string) {
  await page.getByRole("button", { name: /Sort media by/i }).click();
  await page.getByRole("menuitem", { name: label }).click();
}

async function toggleDirection(page: Page) {
  await page.getByRole("button", { name: /Sort ascending|Sort descending/i }).click();
}

async function capture(page: Page, fileName: string) {
  await page.screenshot({ path: path.join(screenshotDir, fileName), fullPage: true });
}

test.beforeEach(async ({ page }) => {
  test.skip(
    !credentials.email || !credentials.password,
    "Set UMBFY_BACKOFFICE_USER and UMBFY_BACKOFFICE_PASSWORD to run visual validation.",
  );

  const orderByFailures: string[] = [];
  page.on("response", async (response) => {
    if (
      response.status() === 400 &&
      /\/umbraco\/management\/api\/v1\/collection\/media/i.test(response.url())
    ) {
      const body = await response.text().catch(() => "");
      if (body.includes("OrderByNotPartOfCollectionConfiguration")) {
        orderByFailures.push(response.url());
      }
    }
  });
  (page as Page & { __mediaOrderFailures?: string[] }).__mediaOrderFailures = orderByFailures;

  await login(page);
  await openMedia(page);
});

test.afterEach(async ({ page }) => {
  const failures = (page as Page & { __mediaOrderFailures?: string[] }).__mediaOrderFailures ?? [];
  expect(failures, "OrderByNotPartOfCollectionConfiguration must not occur").toEqual([]);
});

test("01 default upload date desc", async ({ page }) => {
  await expect(page.getByRole("button", { name: /Sort media by Upload Date/i })).toBeVisible();
  await expect(page.getByRole("button", { name: /Sort descending/i })).toBeVisible();
  await capture(page, "01-media-default.png");
});

test("02 name asc", async ({ page }) => {
  const pending = waitForCollectionSort(page, "name", "asc");
  await selectField(page, "Name");
  await pending;
  await expect(page.getByRole("button", { name: /Sort media by Name/i })).toBeVisible();
  await expect(page.getByRole("button", { name: /Sort ascending/i })).toBeVisible();
  await capture(page, "02-media-name-asc.png");
});

test("03 name desc", async ({ page }) => {
  await selectField(page, "Name");
  const pending = waitForCollectionSort(page, "name", "desc");
  await toggleDirection(page);
  await pending;
  await capture(page, "03-media-name-desc.png");
});

test("04 upload date desc", async ({ page }) => {
  const pending = waitForCollectionSort(page, "createDate", "desc");
  await selectField(page, "Upload Date");
  await pending;
  await capture(page, "04-media-upload-date-desc.png");
});

test("05 file size desc", async ({ page }) => {
  const pending = waitForCollectionSort(page, "umbracoBytes", "desc");
  await selectField(page, "File Size");
  await pending;
  await capture(page, "05-media-size-desc.png");
});

test("06 filters button visible", async ({ page }) => {
  await expect(page.getByRole("button", { name: /Filters/i })).toBeVisible({ timeout: 30_000 });
  await page.getByRole("button", { name: /Filters/i }).click();
  await capture(page, "06-media-filters-popover.png");
});

test("07 collections section view", async ({ page }) => {
  await page.goto("/umbraco/section/media/view/umbfy-collections");
  await expect(page.locator("umbfy-media-order-collections")).toBeVisible({ timeout: 90_000 });
  await expect(page.getByText(/Smart collections/i)).toBeVisible();
  await capture(page, "07-media-collections.png");
});

test("08 insights section view", async ({ page }) => {
  await page.goto("/umbraco/section/media/view/umbfy-insights");
  await expect(page.locator("umbfy-media-order-insights")).toBeVisible({ timeout: 90_000 });
  await expect(page.getByText(/Media Insights/i)).toBeVisible();
  await capture(page, "08-media-insights.png");
});
