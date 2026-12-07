/**
 * Standard Document Type editing: the property appears and disappears as the condition
 * changes, with no reload, and a value typed into it survives being hidden.
 */
import {
  CONTENT_URL,
  expect,
  readProperty,
  test,
  toggleProperty,
  typeInProperty,
  visibleProperties,
} from "../helpers/backoffice";
import { IDS } from "../helpers/ids";
import { provisionAll, setPageValues } from "../helpers/provision";

test("shows and hides a property as the condition changes, without a reload", async ({
  backoffice,
}) => {
  await provisionAll(backoffice);
  await setPageValues(backoffice, false, null);

  const { page } = backoffice;
  await page.goto(CONTENT_URL(IDS.content), { waitUntil: "load" });
  await page.waitForSelector("umb-property", { timeout: 60_000 });
  await page.waitForTimeout(6_000);

  expect(await visibleProperties(page)).toEqual([
    "title",
    "showDetails",
    "cardList",
    "cardGrid",
  ]);

  expect(await toggleProperty(page, "showDetails")).toBe("clicked");
  await page.waitForTimeout(3_000);
  expect(await visibleProperties(page)).toContain("details");

  expect(await toggleProperty(page, "showDetails")).toBe("clicked");
  await page.waitForTimeout(3_000);
  expect(await visibleProperties(page)).not.toContain("details");

  expect(backoffice.consoleErrors()).toEqual([]);
});

test("never clears a value when the property is hidden", async ({ backoffice }) => {
  await provisionAll(backoffice);
  await setPageValues(backoffice, false, null);

  const { page } = backoffice;
  await page.goto(CONTENT_URL(IDS.content), { waitUntil: "load" });
  await page.waitForSelector("umb-property", { timeout: 60_000 });
  await page.waitForTimeout(6_000);

  await toggleProperty(page, "showDetails");
  await page.waitForTimeout(3_000);
  expect(await typeInProperty(page, "details", "Typed while visible")).toBe("typed");
  await page.waitForTimeout(1_500);

  await toggleProperty(page, "showDetails");
  await page.waitForTimeout(3_000);
  await toggleProperty(page, "showDetails");
  await page.waitForTimeout(3_000);

  expect(await readProperty(page, "details")).toBe("Typed while visible");
});
