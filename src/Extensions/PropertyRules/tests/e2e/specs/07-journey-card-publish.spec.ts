/**
 * The specification's acceptance scenario, end to end, as the server decides it: on a
 * standard Document Type, inside a Block List and inside a Block Grid.
 *
 * The point of these tests is the *shape* of an empty value. An empty Multi URL Picker is
 * persisted as the string "[]", not as null or "", so a blank-string emptiness test accepts
 * it and a conditional requirement passes with nothing chosen. Each case therefore asserts
 * the publish verdict, not only that a rule was evaluated.
 */
import { expect, test } from "../helpers/backoffice";
import { IDS } from "../helpers/ids";
import {
  A_LINK,
  provisionAll,
  provisionLinkContent,
  provisionLinkPage,
  provisionRule,
  linkPageRule,
  publishEnglish,
  publishInvariant,
  readLinkValue,
  setLinkPageValues,
  setPageBlock,
} from "../helpers/provision";

test.describe("standard document", () => {
  test.beforeAll(async () => {
    /* provisioning happens in the first test, which owns the backoffice fixture */
  });

  test("an empty Multi URL Picker prevents publishing", async ({ backoffice }) => {
    await provisionLinkPage(backoffice);
    await provisionRule(backoffice, linkPageRule);
    await provisionLinkContent(backoffice);

    // A picker that has held a link and was then emptied is the case that matters: Umbraco
    // persists it as the string "[]", which is neither null nor whitespace. On a property
    // that never held one it stays null. Both mean the editor chose nothing.
    expect((await setLinkPageValues(backoffice, true, A_LINK)).status).toBeLessThan(400);
    expect((await setLinkPageValues(backoffice, true, [])).status).toBeLessThan(400);

    const stored = await readLinkValue(backoffice);
    expect(stored === "null" || stored.includes("[]"), `stored as ${stored}`).toBe(true);

    const blocked = await publishInvariant(backoffice, IDS.linkContent);
    expect(blocked.status).toBe(400);
    expect(JSON.stringify(blocked.body)).toContain("CancelledByEvent");
  });

  test("a chosen link permits publishing", async ({ backoffice }) => {
    expect((await setLinkPageValues(backoffice, true, A_LINK)).status).toBeLessThan(400);

    expect((await publishInvariant(backoffice, IDS.linkContent)).status).toBe(200);
  });

  test("Display Link off removes the requirement and keeps the link that was entered", async ({
    backoffice,
  }) => {
    // A link is there from the previous case. Turning the condition off must neither
    // require the property nor clear it.
    const before = await readLinkValue(backoffice);
    expect(before).toContain("example.org");

    expect((await setLinkPageValues(backoffice, false, JSON.parse(before))).status).toBeLessThan(
      400,
    );
    expect((await publishInvariant(backoffice, IDS.linkContent)).status).toBe(200);
    expect(await readLinkValue(backoffice)).toContain("example.org");
  });

  test("an item with no identity is still an empty picker", async ({ backoffice }) => {
    // The picker can hold a row that names nothing: no url, no udi, no content key. The
    // editor sees an empty picker, and so must the server.
    expect(
      (
        await setLinkPageValues(backoffice, true, [
          { name: "", url: null, target: null, queryString: null, unique: null },
        ])
      ).status,
    ).toBeLessThan(400);

    expect((await publishInvariant(backoffice, IDS.linkContent)).status).toBe(400);
  });
});

for (const kind of ["list", "grid"] as const) {
  const editor = kind === "list" ? "Block List" : "Block Grid";

  test.describe(`${editor} block`, () => {
    test(`an empty picker in a ${editor} block prevents publishing`, async ({ backoffice }) => {
      await provisionAll(backoffice);

      expect((await setPageBlock(backoffice, kind, true, [])).status).toBeLessThan(400);

      const blocked = await publishEnglish(backoffice);
      expect(blocked.status).toBe(400);
      expect(JSON.stringify(blocked.body)).toContain("CancelledByEvent");
    });

    test(`a chosen link in a ${editor} block permits publishing`, async ({ backoffice }) => {
      expect((await setPageBlock(backoffice, kind, true, A_LINK)).status).toBeLessThan(400);

      expect((await publishEnglish(backoffice)).status).toBe(200);
    });

    test(`Display Link off in a ${editor} block removes the requirement`, async ({
      backoffice,
    }) => {
      expect((await setPageBlock(backoffice, kind, false, [])).status).toBeLessThan(400);

      expect((await publishEnglish(backoffice)).status).toBe(200);
    });
  });
}
