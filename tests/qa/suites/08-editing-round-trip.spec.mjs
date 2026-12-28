import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest } from "../lib/backoffice.mjs";
import { open } from "../lib/site.mjs";

/**
 * An edit has to reach the website. This drives Umbraco's own document endpoints, the ones the backoffice
 * calls when an editor saves, then reads the published page back, then puts the value as it was.
 */
test("a saved edit reaches the published page, and leaves the page as it was @critical", async ({ page }) => {
  test.setTimeout(240_000);
  const { api } = await signIn(page);
  const site = await siteUnderTest(api);

  const before = await api(`document/${site.homeKey}`);
  expect(before.ok, `could not read the home document: ${before.status}`).toBe(true);

  const variants = before.body.variants ?? [];
  const original = (before.body.values ?? []).map((v) => ({ ...v }));
  const marker = `QA round trip ${Date.now()}`;

  // The meta title is the one value that has to reach the page's <title>: a change that saves but never
  // renders means the published cache, not the save, is what broke.
  const put = async (metaTitle) => {
    const values = original.filter((v) => v.alias !== "metaTitle");
    if (metaTitle !== null) {
      values.push({ editorAlias: "Umbraco.TextBox", alias: "metaTitle", culture: null, segment: null, value: metaTitle });
    }
    const response = await api(`document/${site.homeKey}`, {
      method: "PUT",
      data: { values, variants },
    });
    expect(response.ok, `saving the document failed: ${response.status} ${JSON.stringify(response.body)}`).toBe(true);
    const published = await api(`document/${site.homeKey}/publish`, {
      method: "PUT",
      data: { publishSchedules: variants.map((v) => ({ culture: v.culture ?? null })) },
    });
    expect(published.ok, `publishing failed: ${published.status} ${JSON.stringify(published.body)}`).toBe(true);
  };

  try {
    await put(marker);
    await expect.poll(async () => (await open(page, "/")).status, { timeout: 60_000 }).toBe(200);
    await expect.poll(async () => {
      await page.reload();
      return page.title();
    }, { timeout: 60_000, message: "the saved meta title never appeared on the published page" })
      .toContain(marker);
  } finally {
    await put(original.find((v) => v.alias === "metaTitle")?.value ?? null);
  }

  await open(page, "/");
  await expect.poll(() => page.title(), { timeout: 60_000, message: "the page was left carrying the test value" })
    .not.toContain(marker);
});
