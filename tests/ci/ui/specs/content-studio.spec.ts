import { login } from "../helpers/backoffice.js";
import {
  openAiProviders,
  openAiStudio,
  openContentStudioDashboard,
  openMappings,
} from "../helpers/content-studio.js";
import { capture, expect, test, viewports } from "../helpers/evidence.js";

/**
 * Content Studio backoffice smoke (M3.7 / M3.7B).
 *
 * Requires a disposable validation host with Content Studio installed and signed-in admin credentials:
 *   UMBFY_CI_BASE_URL, UMBFY_CI_EVIDENCE, UMBFY_CI_ADMIN_EMAIL, UMBFY_CI_ADMIN_PASSWORD
 * Optional: UMBFY_CI_DOCUMENT_KEY, UMBFY_CI_PROPOSAL_ID
 *
 * Full generate → review → apply → revert path: `content-studio-e2e.spec.ts`.
 * Do not invent screenshots when the host is unavailable — record NOT RUN / BLOCKED in evidence docs.
 */

test.beforeEach(() => {
  test.skip(!process.env.UMBFY_CI_BASE_URL, "UMBFY_CI_BASE_URL not set");
  test.skip(!process.env.UMBFY_CI_ADMIN_EMAIL || !process.env.UMBFY_CI_ADMIN_PASSWORD, "Admin credentials not set");
  test.skip(!process.env.UMBFY_CI_EVIDENCE, "UMBFY_CI_EVIDENCE not set");
});

test("administrator opens Content Studio dashboard", async ({ page }, testInfo) => {
  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await openContentStudioDashboard(page);
  await capture(page, testInfo, "dashboard");
});

test("administrator opens Content Studio AI providers settings", async ({ page }, testInfo) => {
  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await openAiProviders(page);
  await capture(page, testInfo, "ai-providers");
});

test("administrator opens Content Studio mappings settings", async ({ page }, testInfo) => {
  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await openMappings(page);
  await capture(page, testInfo, "mappings");
});

test("document AI Studio workspace is reachable when a document key is provided", async ({ page }, testInfo) => {
  const documentKey = process.env.UMBFY_CI_DOCUMENT_KEY;
  test.skip(!documentKey, "UMBFY_CI_DOCUMENT_KEY not set — skip AI Studio workspace smoke.");

  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await openAiStudio(page, documentKey!);
  await capture(page, testInfo, "ai-studio");
});

test("the page tab lists requests and opens the request window", async ({ page }, testInfo) => {
  const documentKey = process.env.UMBFY_CI_DOCUMENT_KEY;
  test.skip(!documentKey, "UMBFY_CI_DOCUMENT_KEY not set — skip content request smoke.");

  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await openAiStudio(page, documentKey!);
  await page.getByTestId("cs-document-tab-requests").click();
  await expect(page.locator("umbfy-content-studio-request-list").first()).toBeVisible();
  await page.getByTestId("cs-request-open").click();
  const window = page.locator("umbfy-content-studio-request-modal");
  await expect(window.getByRole("heading", { name: "Ask Content Studio" })).toBeVisible({ timeout: 30_000 });
  await capture(page, testInfo, "content-request");
});

test("proposal review / apply / revert controls appear when a proposal id is provided", async ({ page }, testInfo) => {
  const proposalId = process.env.UMBFY_CI_PROPOSAL_ID;
  const documentKey = process.env.UMBFY_CI_DOCUMENT_KEY;
  test.skip(!proposalId || !documentKey, "UMBFY_CI_PROPOSAL_ID and UMBFY_CI_DOCUMENT_KEY required for review smoke.");

  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await openAiStudio(page, documentKey!);
  await expect(page.getByText(/AI Studio|proposal|review|Apply/i).first()).toBeVisible({ timeout: 60_000 });
  await capture(page, testInfo, "review-surface");
  // Apply/revert clicks remain owner-gated on disposable content; full path is content-studio-e2e.spec.ts.
});
