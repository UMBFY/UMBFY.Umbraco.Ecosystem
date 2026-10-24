import { expect, type Page } from "@playwright/test";

export async function login(page: Page): Promise<void> {
  const email = process.env.UMBFY_CI_ADMIN_EMAIL;
  const password = process.env.UMBFY_CI_ADMIN_PASSWORD;
  if (!email || !password) {
    throw new Error("Disposable backoffice credentials are not in the process environment.");
  }

  await page.goto("/umbraco/login");
  const username = page.locator('uui-input[name="username"] input, input[name="username"], input[type="email"]').first();
  await username.waitFor({ state: "visible" });
  await username.fill(email);
  await page.locator('uui-input[name="password"] input, input[name="password"], input[type="password"]').first().fill(password);
  await page.locator('uui-button[type="submit"], button[type="submit"]').first().click();
  await page.waitForURL(/\/umbraco(\/|$)/, { timeout: 60_000 });
  await expect(page).not.toHaveURL(/\/login/);
}

export function summaryField(page: Page) {
  return page.locator('[data-mark="property:summary"] input, [data-mark="property:summary"] textarea').first();
}

export async function openDocument(page: Page, key: string): Promise<void> {
  await page.goto(`/umbraco/section/content/workspace/document/edit/${key}`);
  await page.waitForURL(new RegExp(`/workspace/document/edit/${key}`), { timeout: 60_000 });
  await summaryField(page).waitFor({ state: "visible", timeout: 30_000 });
}
