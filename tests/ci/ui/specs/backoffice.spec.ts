import { login, openDocument, summaryField } from "../helpers/backoffice.js";
import { capture, expect, readSeed, test, viewports } from "../helpers/evidence.js";

test("administrator opens the installed Content Guard dashboard", async ({ page }, testInfo) => {
  const seed = await readSeed();
  const contentGuard = seed.packages.find((item) => item.id === "UMBFY.Umbraco.ContentGuard");
  expect(contentGuard?.version, "built Content Guard version").toBeTruthy();

  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await page.goto("/umbraco/login");
  await expect(page.locator('input[type="password"]').first()).toBeVisible();
  await capture(page, testInfo, "initial");

  await login(page);
  await page.goto("/umbraco/section/content/dashboard/content-guard");
  await expect(page.getByText("UMBFY Content Guard").first()).toBeVisible();
  await expect(page.getByText("Content Health").first()).toBeVisible();
  await capture(page, testInfo, "result");
});

test("saved summary survives reload and is published to the frontend", async ({ page }, testInfo) => {
  const seed = await readSeed();
  const updated = `${seed.articleSummary} Updated by CI.`;
  await page.setViewportSize({ width: viewports[0].width, height: viewports[0].height });
  await login(page);
  await openDocument(page, seed.articleKey);
  const summary = summaryField(page);
  await expect(summary).toHaveValue(seed.articleSummary);
  await capture(page, testInfo, "initial");

  await summary.fill(updated);
  const publish = page.getByRole("button", { name: /save and publish/i });
  await expect(publish).toBeEnabled();
  await publish.click();
  await expect(summary).toHaveValue(updated);
  await capture(page, testInfo, "saved");

  await page.reload();
  await openDocument(page, seed.articleKey);
  await expect(summaryField(page)).toHaveValue(updated);
  await capture(page, testInfo, "reloaded");

  await page.goto(seed.articlePath);
  await expect(page.getByTestId("ci-summary")).toHaveText(updated);
  await capture(page, testInfo, "result");
});
