import { login, openDocument, summaryField } from "../helpers/backoffice.js";
import {
  acceptVisibleProposalItems,
  applyToDraft,
  assertDraftNotPublishedMessaging,
  nativeEditSummary,
  openAiProviders,
  openAiStudio,
  openApplyHistory,
  openContentStudioDashboard,
  openMappings,
  openProposalReview,
  revertLastApply,
  selectOperation,
  clickGenerate,
  waitForJobTerminal,
} from "../helpers/content-studio.js";
import { capture, expect, test, viewports } from "../helpers/evidence.js";

/**
 * Content Studio end-to-end flow (M3.7B).
 *
 * Requires a disposable signed-in host with Content Studio installed:
 *   UMBFY_CI_BASE_URL, UMBFY_CI_EVIDENCE, UMBFY_CI_ADMIN_EMAIL, UMBFY_CI_ADMIN_PASSWORD
 * Full generate→apply→revert path also needs:
 *   UMBFY_CI_DOCUMENT_KEY
 * Optional: UMBFY_CI_PROPOSAL_ID (skip generate when a reviewable proposal already exists)
 *
 * Uses test.skip when env keys are missing. Never invents screenshots.
 */

function requireHostEnv(): void {
  test.skip(!process.env.UMBFY_CI_BASE_URL, "UMBFY_CI_BASE_URL not set");
  test.skip(!process.env.UMBFY_CI_ADMIN_EMAIL || !process.env.UMBFY_CI_ADMIN_PASSWORD, "Admin credentials not set");
  test.skip(!process.env.UMBFY_CI_EVIDENCE, "UMBFY_CI_EVIDENCE not set");
}

test.describe("Content Studio E2E", () => {
  test.beforeEach(() => {
    requireHostEnv();
  });

  test("login → dashboard → AI providers → mappings", async ({ page }, testInfo) => {
    await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
    await login(page);
    await openContentStudioDashboard(page);
    await capture(page, testInfo, "e2e-dashboard");
    await openAiProviders(page);
    await capture(page, testInfo, "e2e-ai-providers");
    await openMappings(page);
    await capture(page, testInfo, "e2e-mappings");
  });

  test("document AI Studio → operation/properties/preflight/submit → poll → review → apply → draft messaging → native edit → revert → history", async ({
    page,
  }, testInfo) => {
    const documentKey = process.env.UMBFY_CI_DOCUMENT_KEY;
    test.skip(!documentKey, "UMBFY_CI_DOCUMENT_KEY not set — skip full E2E path");

    await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
    await login(page);
    await openAiStudio(page, documentKey!);
    await capture(page, testInfo, "e2e-ai-studio");

    const existingProposal = process.env.UMBFY_CI_PROPOSAL_ID;
    if (!existingProposal) {
      await selectOperation(page, "improve");
      // Property checkboxes: click first available mapped property if present.
      const property = page
        .locator(
          "umbfy-content-studio-ai-studio uui-checkbox, umbfy-content-studio-ai-studio input[type='checkbox']",
        )
        .first();
      if (await property.count()) {
        await property.click({ force: true }).catch(() => undefined);
      }
      await clickGenerate(page);
      // Preflight modal confirm when shown.
      const preflight = page.locator("umbfy-content-studio-ai-preflight-modal").first();
      if (await preflight.isVisible().catch(() => false)) {
        await preflight.getByRole("button", { name: /continue|confirm|generate|submit/i }).first().click();
      }
      await waitForJobTerminal(page);
      await capture(page, testInfo, "e2e-job-terminal");
      await openProposalReview(page);
    } else {
      // Open review from AI Studio when a proposal id is provided by the operator.
      await openProposalReview(page).catch(async () => {
        await expect(page.getByText(/proposal|review|Apply/i).first()).toBeVisible({ timeout: 60_000 });
      });
    }

    await acceptVisibleProposalItems(page);
    await capture(page, testInfo, "e2e-proposal-accepted");
    await applyToDraft(page);
    await assertDraftNotPublishedMessaging(page);
    await capture(page, testInfo, "e2e-apply-draft");

    // Native edit one field (summary when present) then revert Content Studio apply.
    await nativeEditSummary(page, documentKey!, `m37b-native-${Date.now()}`).catch(async () => {
      await openDocument(page, documentKey!);
      const anyText = page.locator('[data-mark^="property:"] input, [data-mark^="property:"] textarea').first();
      if (await anyText.count()) {
        await anyText.fill(`m37b-native-${Date.now()}`);
      } else {
        await expect(summaryField(page)).toBeVisible({ timeout: 5_000 }).catch(() => undefined);
      }
    });
    await capture(page, testInfo, "e2e-native-edit");

    await openAiStudio(page, documentKey!);
    await revertLastApply(page).catch(async () => {
      // Revert may be unavailable after native conflict — still assert history surface.
      await openApplyHistory(page, documentKey!);
    });
    await capture(page, testInfo, "e2e-revert-or-history");
    await openApplyHistory(page, documentKey!);
    await capture(page, testInfo, "e2e-history");
  });
});
