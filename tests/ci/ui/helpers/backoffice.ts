import { expect, type Page } from "@playwright/test";

const bearerByPage = new WeakMap<Page, string>();

/**
 * Playwright redacts JWTs in Node-side network observers to the literal "[redacted]".
 * That sentinel is still a usable handle: when passed into page.evaluate(fetch),
 * Playwright restores the real secret for the browser call.
 */
function isTokenHandle(value: string | undefined | null): value is string {
  return !!value && value.length > 0;
}

export function watchBackofficeToken(page: Page): void {
  page.on("request", (req) => {
    const auth = req.headers()["authorization"];
    if (auth?.startsWith("Bearer ") && isTokenHandle(auth.slice(7))) {
      bearerByPage.set(page, auth.slice(7));
    }
  });
}

export function rememberBearer(page: Page, token: string): void {
  if (!isTokenHandle(token)) return;
  bearerByPage.set(page, token.startsWith("Bearer ") ? token.slice(7) : token);
}

export function readRememberedBearer(page: Page): string | undefined {
  return bearerByPage.get(page);
}

export function clearRememberedBearer(page: Page): void {
  bearerByPage.delete(page);
}

export async function login(page: Page, credentials?: { email: string; password: string }): Promise<void> {
  const email = credentials?.email ?? process.env.UMBFY_CI_ADMIN_EMAIL;
  const password = credentials?.password ?? process.env.UMBFY_CI_ADMIN_PASSWORD;
  if (!email || !password) {
    throw new Error("Disposable backoffice credentials are not in the process environment.");
  }

  clearRememberedBearer(page);
  watchBackofficeToken(page);

  await page.goto("/umbraco/login", { waitUntil: "domcontentloaded", timeout: 120_000 });
  const username = page
    .locator("#username-input, input[name='username'], uui-input[name='username'] input, input[type='email']")
    .first();
  await username.waitFor({ state: "visible", timeout: 30_000 });
  await username.fill(email);
  await page
    .locator("#password-input, input[name='password'], uui-input[name='password'] input, input[type='password']")
    .first()
    .fill(password);

  // Prefer a settled authenticated section URL — bare /umbraco can flash during failed OAuth.
  const navigation = page.waitForURL(/\/umbraco\/section(\/|$)/i, { timeout: 60_000 });
  await page.getByRole("button", { name: /login/i }).click().catch(async () => {
    await page.locator('uui-button[type="submit"], button[type="submit"]').first().click();
  });
  await navigation;
  await expect(page).not.toHaveURL(/\/login/i);

  for (let i = 0; i < 40 && !readRememberedBearer(page); i++) {
    if (i === 0 || i === 5 || i === 15) {
      await page
        .goto("/umbraco/section/content", { waitUntil: "commit", timeout: 15_000 })
        .catch(() => undefined);
    }
    await page.waitForTimeout(250);
  }

  expect(readRememberedBearer(page), "login must capture a back-office access token handle").toBeTruthy();
}

export function summaryField(page: Page) {
  return page.locator('[data-mark="property:summary"] input, [data-mark="property:summary"] textarea').first();
}

export async function openDocument(page: Page, key: string): Promise<void> {
  await page.goto(`/umbraco/section/content/workspace/document/edit/${key}`);
  await page.waitForURL(new RegExp(`/workspace/document/edit/${key}`), { timeout: 60_000 });
  await summaryField(page).waitFor({ state: "visible", timeout: 30_000 });
}
