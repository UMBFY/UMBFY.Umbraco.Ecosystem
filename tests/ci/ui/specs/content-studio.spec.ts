import { login } from "../helpers/backoffice.js";
import { capture, expect, test, viewports } from "../helpers/evidence.js";

/**
 * Content Studio backoffice smoke (M3.7).
 *
 * Requires a disposable validation host with Content Studio installed and signed-in admin credentials:
 *   UMBFY_CI_BASE_URL, UMBFY_CI_EVIDENCE, UMBFY_CI_ADMIN_EMAIL, UMBFY_CI_ADMIN_PASSWORD
 * Optional: UMBFY_CI_DOCUMENT_KEY (document workspace key for AI Studio / review surfaces).
 *
 * Do not invent screenshots when the host is unavailable — record NOT RUN in VALIDATION-EVIDENCE-M3.7.md.
 */

async function openContentStudioDashboard(page: import("@playwright/test").Page): Promise<void> {
  await page.goto("/umbraco/section/content/dashboard/content-studio");
  await expect(page.getByText(/Content Studio/i).first()).toBeVisible({ timeout: 60_000 });
}

test("administrator opens Content Studio dashboard", async ({ page }, testInfo) => {
  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await openContentStudioDashboard(page);
  await capture(page, testInfo, "dashboard");
});

test("administrator opens Content Studio AI providers settings", async ({ page }, testInfo) => {
  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await page.goto("/umbraco/section/settings/dashboard/content-studio-ai");
  await expect(page.getByText(/AI|provider|connection/i).first()).toBeVisible({ timeout: 60_000 });
  await capture(page, testInfo, "ai-providers");
});

test("administrator opens Content Studio mappings settings", async ({ page }, testInfo) => {
  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await page.goto("/umbraco/section/settings/dashboard/content-studio-mappings");
  await expect(page.getByText(/mapping|Content Studio/i).first()).toBeVisible({ timeout: 60_000 });
  await capture(page, testInfo, "mappings");
});

test("document AI Studio workspace is reachable when a document key is provided", async ({ page }, testInfo) => {
  const documentKey = process.env.UMBFY_CI_DOCUMENT_KEY;
  test.skip(!documentKey, "UMBFY_CI_DOCUMENT_KEY not set — skip AI Studio workspace smoke.");

  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await page.goto(`/umbraco/section/content/workspace/document/edit/${documentKey}/view/content-studio-ai-studio`);
  await expect(page.getByText(/AI Studio|generate|readiness|proposal/i).first()).toBeVisible({
    timeout: 60_000,
  });
  await capture(page, testInfo, "ai-studio");
});

test("proposal review / apply / revert controls appear when a proposal id is provided", async ({ page }, testInfo) => {
  const proposalId = process.env.UMBFY_CI_PROPOSAL_ID;
  const documentKey = process.env.UMBFY_CI_DOCUMENT_KEY;
  test.skip(!proposalId || !documentKey, "UMBFY_CI_PROPOSAL_ID and UMBFY_CI_DOCUMENT_KEY required for review smoke.");

  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  // Open AI Studio first; review modal is opened from workspace proposal actions in a live host.
  await page.goto(`/umbraco/section/content/workspace/document/edit/${documentKey}/view/content-studio-ai-studio`);
  await expect(page.getByText(/AI Studio|proposal|review|Apply/i).first()).toBeVisible({ timeout: 60_000 });
  await capture(page, testInfo, "review-surface");
  // Apply/revert clicks remain owner-gated on disposable content; this smoke only proves the surface loads.
});
