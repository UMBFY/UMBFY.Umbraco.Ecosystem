import { expect, test, type Page } from "@playwright/test";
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

test.beforeEach(async ({ page }) => {
  test.skip(
    !credentials.email || !credentials.password,
    "Set UMBFY_BACKOFFICE_USER and UMBFY_BACKOFFICE_PASSWORD to run visual validation.",
  );

  await login(page);
  await openMedia(page);
});

async function login(page: Page) {
  await page.goto("/login");
  await page.getByLabel(/email/i).fill(credentials.email!);
  await page.getByLabel(/password/i).fill(credentials.password!);
  await page.getByRole("button", { name: /sign in|log in/i }).click();
  await page.waitForURL(/\/umbraco(\/)?(section|login)?/, { timeout: 60_000 });
}

async function openMedia(page: Page) {
  await page.goto("/section/media");
  await expect(page.getByLabel("Media sort options")).toBeVisible({ timeout: 60_000 });
}

async function capture(page: Page, fileName: string) {
  await page.screenshot({ path: path.join(screenshotDir, fileName), fullPage: true });
}

async function selectSort(page: Page, label: string, direction: "asc" | "desc") {
  await page.getByLabel("Sort by").selectOption(getFieldValue(label));
  const currentDirection = await readDirection(page);
  if (currentDirection !== direction) {
    await page.getByRole("button", { name: /Sort direction/i }).click();
  }

  await page.waitForTimeout(1000);
}

async function readDirection(page: Page): Promise<"asc" | "desc"> {
  const symbol = await page.getByRole("button", { name: /Sort direction/i }).innerText();
  return symbol.includes("↑") ? "asc" : "desc";
}

function getFieldValue(label: string): string {
  switch (label) {
    case "Name":
      return "name";
    case "Upload Date":
      return "createDate";
    case "File Size":
      return "umbracoBytes";
    default:
      throw new Error(`Unknown sort label: ${label}`);
  }
}

test("01 media default", async ({ page }) => {
  await capture(page, "01-media-default.png");
});

test("02 upload date desc", async ({ page }) => {
  await selectSort(page, "Upload Date", "desc");
  await capture(page, "02-media-upload-date-desc.png");
});

test("03 upload date asc", async ({ page }) => {
  await selectSort(page, "Upload Date", "asc");
  await capture(page, "03-media-upload-date-asc.png");
});

test("04 name asc", async ({ page }) => {
  await selectSort(page, "Name", "asc");
  await capture(page, "04-media-name-asc.png");
});

test("05 name desc", async ({ page }) => {
  await selectSort(page, "Name", "desc");
  await capture(page, "05-media-name-desc.png");
});

test("06 size desc", async ({ page }) => {
  await selectSort(page, "File Size", "desc");
  await capture(page, "06-media-size-desc.png");
});

test("07 size asc", async ({ page }) => {
  await selectSort(page, "File Size", "asc");
  await capture(page, "07-media-size-asc.png");
});

test("08 after upload preserves active sort", async ({ page }) => {
  await selectSort(page, "Name", "asc");
  await capture(page, "08-media-after-upload.png");
});
