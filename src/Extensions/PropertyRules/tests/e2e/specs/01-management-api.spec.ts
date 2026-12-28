/**
 * Provisions the acceptance-scenario schema and rules, and checks the Management API
 * surface while doing it. Runs first; the later specs depend on what it creates.
 */
import { expect, test } from "../helpers/backoffice";
import { IDS, RULES_ROOT } from "../helpers/ids";
import { journeyCardRule, pageRule, provisionAll, provisionRule } from "../helpers/provision";

test("provisions the acceptance scenario and serves it back", async ({ backoffice }) => {
  await provisionAll(backoffice);

  const schema = await backoffice.api<{ properties: { alias: string; operators: string[] }[] }>(
    `${RULES_ROOT}/rules/schema/${IDS.journeyCard}`,
  );
  expect(schema.status).toBe(200);

  const aliases = schema.body.properties.map((property) => property.alias);
  expect(aliases).toEqual([
    "title",
    "description",
    "displayLink",
    "link",
    "linkTitle",
    "linkIcon",
  ]);

  // Operators are offered per property type, not as one global list: a True/False property
  // must not be offered "contains".
  const displayLink = schema.body.properties.find((p) => p.alias === "displayLink");
  const title = schema.body.properties.find((p) => p.alias === "title");
  expect(displayLink?.operators).toContain("isTrue");
  expect(displayLink?.operators).not.toContain("contains");
  expect(title?.operators).toContain("contains");
  expect(title?.operators).not.toContain("isTrue");
});

test("validates a rule before storing it", async ({ backoffice }) => {
  const clean = await backoffice.api<unknown[]>(`${RULES_ROOT}/rules/validate`, {
    method: "POST",
    body: journeyCardRule,
  });
  expect(clean.status).toBe(200);
  expect(clean.body).toEqual([]);

  // Hidden and required on the same branch would leave the editor unable to publish.
  const trap = structuredClone(journeyCardRule);
  trap.specification.targets[0].onMatch.visibility = "hide";
  const flagged = await backoffice.api<{ code: string; severity: string }[]>(
    `${RULES_ROOT}/rules/validate`,
    { method: "POST", body: trap },
  );
  expect(flagged.status).toBe(200);
  expect(flagged.body.some((finding) => finding.severity === "error")).toBe(true);
});

test("serves the runtime feed and reports no diagnostics", async ({ backoffice }) => {
  await provisionRule(backoffice, journeyCardRule);
  await provisionRule(backoffice, pageRule);

  const runtime = await backoffice.api<{ total: number }>(
    `${RULES_ROOT}/runtime/${IDS.journeyCard}`,
  );
  expect(runtime.status).toBe(200);
  expect(runtime.body.total).toBeGreaterThan(0);

  const diagnostics = await backoffice.api<unknown[]>(`${RULES_ROOT}/rules/diagnostics`);
  expect(diagnostics.status).toBe(200);
  expect(diagnostics.body).toEqual([]);
});

test("refuses an unauthenticated call", async ({ backoffice }) => {
  // Deliberately without the captured Authorization header.
  const status = await backoffice.page.evaluate(async (path) => {
    const response = await fetch(path);
    return response.status;
  }, `${RULES_ROOT}/rules?skip=0&take=1`);

  expect(status).toBe(401);
});
