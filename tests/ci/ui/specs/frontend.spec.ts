import { capture, expect, readSeed, test, viewports } from "../helpers/evidence.js";

for (const viewport of viewports) {
  test(`frontend page and navigation (${viewport.name})`, async ({ page }, testInfo) => {
    const seed = await readSeed();
    await page.setViewportSize({ width: viewport.width, height: viewport.height });
    await page.goto(seed.homePath);
    await expect(page.getByTestId("ci-ready")).toBeVisible();
    await expect(page.getByTestId("ci-title")).toHaveText(seed.homeName);
    await expect(page.getByTestId("ci-summary")).toHaveText(seed.homeSummary);
    await capture(page, testInfo, "initial");

    await page.getByTestId("ci-nav").click();
    await expect(page.getByTestId("ci-title")).toHaveText(seed.articleName);
    await expect(page.getByTestId("ci-summary")).toHaveText(seed.articleSummary);
    await capture(page, testInfo, "result");
  });
}
