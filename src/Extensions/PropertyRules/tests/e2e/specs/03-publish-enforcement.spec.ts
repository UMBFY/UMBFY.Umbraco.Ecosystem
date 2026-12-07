/**
 * Server-side enforcement. The browser is not involved in the decision: the Management API
 * itself must refuse to publish a document whose conditionally required property is empty,
 * and must not refuse when the condition does not match.
 */
import { expect, test } from "../helpers/backoffice";
import { provisionAll, publishEnglish, setPageValues } from "../helpers/provision";

test("blocks a publish when a conditionally required property is empty", async ({
  backoffice,
}) => {
  await provisionAll(backoffice);

  expect((await setPageValues(backoffice, true, null)).status).toBeLessThan(400);
  const blocked = await publishEnglish(backoffice);

  expect(blocked.status).toBe(400);
  expect(JSON.stringify(blocked.body)).toContain("CancelledByEvent");
});

test("allows the publish once the value is there", async ({ backoffice }) => {
  expect((await setPageValues(backoffice, true, "Filled in")).status).toBeLessThan(400);

  expect((await publishEnglish(backoffice)).status).toBe(200);
});

test("does not block when the condition does not match", async ({ backoffice }) => {
  // The property is empty, but the rule does not require it on this branch, so publishing
  // must go through. A false block here would be worse than no enforcement at all.
  expect((await setPageValues(backoffice, false, null)).status).toBeLessThan(400);

  expect((await publishEnglish(backoffice)).status).toBe(200);
});

test("still saves a draft that could not be published", async ({ backoffice }) => {
  // Draft saving is Umbraco's behaviour and the package leaves it alone.
  expect((await setPageValues(backoffice, true, null)).status).toBeLessThan(400);
  expect((await publishEnglish(backoffice)).status).toBe(400);
  expect((await setPageValues(backoffice, true, null)).status).toBeLessThan(400);
});
