import { expect, type Page } from "@playwright/test";

/** M3.10.1 Unified Studio section helpers. */

export const STUDIO_SECTION_PATH = "/umbraco/section/content-studio";

export async function openStudioSection(page: Page, view = "overview"): Promise<void> {
  await page.goto(`${STUDIO_SECTION_PATH}/view/${view}`);
  await expect(page.locator("umbfy-content-studio-section").first()).toBeVisible({ timeout: 60_000 });
  await expect(page.locator("umbfy-content-studio-section-main-views").first()).toBeVisible({
    timeout: 60_000,
  });
}

export async function expectStudioNavVisible(page: Page): Promise<void> {
  const nav = page.locator("umbfy-content-studio-section-main-views");
  await expect(nav.getByText(/Workspace/i).first()).toBeVisible({ timeout: 30_000 });
  await expect(nav.getByText(/Intelligence/i).first()).toBeVisible({ timeout: 15_000 });
  await expect(nav.getByText(/Management/i).first()).toBeVisible({ timeout: 15_000 });
  await expect(nav.getByRole("link", { name: /Overview/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /^Setup$/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Create page/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Improve text/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Content Explorer/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Health/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Business/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Knowledge/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Proposals/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Activity/i }).first()).toBeVisible();
  await expect(nav.getByRole("link", { name: /Settings/i }).first()).toBeVisible();
}

export async function expectOverviewReady(page: Page): Promise<void> {
  await expect(page.locator("umbfy-content-studio-studio-overview").first()).toBeVisible({
    timeout: 60_000,
  });
  await expect(page.locator('[data-testid="cs-studio-toolbar"]').first()).toBeVisible({
    timeout: 60_000,
  });
  // Wait until overview content settles (heading or honest empty/error state).
  await expect(
    page
      .locator("umbfy-content-studio-studio-overview")
      .getByText(/Overview|Readiness|Recommended setup|unavailable|Unauthorized|Forbidden/i)
      .first(),
  ).toBeVisible({ timeout: 60_000 });
}

export async function navigateStudioView(page: Page, pathname: string): Promise<void> {
  await page.locator("umbfy-content-studio-section-main-views a").filter({ hasText: new RegExp(pathname === "overview" ? "^Overview$" : pathname, "i") }).first().click().catch(async () => {
    await page.goto(`${STUDIO_SECTION_PATH}/view/${pathname}`);
  });
  await page.waitForURL(new RegExp(`/section/content-studio/view/${pathname}`), { timeout: 30_000 });
}

export async function selectStudioWebsite(page: Page, optionTextOrValue: string): Promise<string> {
  const select = page.locator('[data-testid="cs-studio-website"]').first();
  await expect(select).toBeVisible({ timeout: 60_000 });
  const options = select.locator("option");
  const count = await options.count();
  expect(count).toBeGreaterThan(0);
  let matchedValue = "";
  for (let i = 0; i < count; i++) {
    const opt = options.nth(i);
    const label = ((await opt.textContent()) ?? "").trim();
    const value = (await opt.getAttribute("value")) ?? "";
    if (!value) continue;
    // Labels must be human-readable (not raw GUID-only).
    expect(label.length).toBeGreaterThan(0);
    expect(label).not.toMatch(/^[0-9a-f-]{36}$/i);
    if (
      label.toLowerCase().includes(optionTextOrValue.toLowerCase()) ||
      value.toLowerCase() === optionTextOrValue.toLowerCase()
    ) {
      matchedValue = value;
      break;
    }
  }
  if (!matchedValue) {
    matchedValue = (await options.nth(0).getAttribute("value")) ?? "";
  }
  await select.selectOption(matchedValue);
  return matchedValue;
}

export async function selectStudioCulture(page: Page, isoCode: string): Promise<void> {
  const select = page.locator('[data-testid="cs-studio-culture"]').first();
  await expect(select).toBeVisible({ timeout: 30_000 });
  const count = await select.locator("option").count();
  if (count === 0) return;
  await select.selectOption({ value: isoCode }).catch(async () => {
    await select.selectOption({ label: new RegExp(isoCode, "i") });
  });
}

export async function toggleTheme(page: Page, mode: "light" | "dark"): Promise<void> {
  // Prefer user preference when available; fall back to data-theme / class on html.
  await page.evaluate((desired) => {
    const root = document.documentElement;
    root.setAttribute("data-theme", desired);
    root.classList.toggle("uui-light", desired === "light");
    root.classList.toggle("uui-dark", desired === "dark");
    root.style.colorScheme = desired;
  }, mode);
}

export async function openLegacyContentStudioDashboard(page: Page): Promise<void> {
  await page.goto("/umbraco/section/content/dashboard/content-studio");
  // Legacy dashboard should redirect into Studio (bridge still registered).
  await page.waitForURL(/\/section\/content-studio\//, { timeout: 60_000 }).catch(() => undefined);
}
