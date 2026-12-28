import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest } from "../lib/backoffice.mjs";
import { open } from "../lib/site.mjs";

/**
 * V1 issue #270 — the header's burger menu and the optional bottom dock.
 *
 * Both are shipped (0.95) and covered by unit tests at the markup level; what those cannot show is the
 * behaviour in a browser: that the drawer is a modal dialog, that Tab stays inside it, that Escape closes it
 * and gives focus back to the button that opened it, that the page behind it does not scroll, and that the
 * dock's Menu entry drives the same panel rather than a menu of its own.
 *
 * The dock is off by default, so the tests that need one turn it on through the management API — the same
 * single JSON property (headerDesign) the Header Designer writes — and put the stored value back afterwards.
 * The run's setup project has already established that this website is a disposable one (it empties and
 * refills it), so the guard is not repeated here; what is repeated, every time, is the restore.
 */
const PHONE = { width: 390, height: 844 };
const HEADER_DOCUMENT_TYPE = "a1000001-0008-4000-8000-000000000035";

/** The header node of the website under test, found by its document type's fixed key. */
async function headerNode(api, homeKey) {
  const seen = new Set();
  const search = async (parentId, depth) => {
    if (depth > 4 || seen.has(parentId)) return null;
    seen.add(parentId);
    const response = await api(`tree/document/children?parentId=${parentId}&skip=0&take=200`);
    const items = response.ok ? (response.body?.items ?? []) : [];
    for (const item of items) {
      if (item.documentType?.id === HEADER_DOCUMENT_TYPE) return item;
    }
    for (const item of items) {
      if (!item.hasChildren) continue;
      const hit = await search(item.id, depth + 1);
      if (hit) return hit;
    }
    return null;
  };

  // The Header node lives in the website's settings tree, which is a root of its own beside the home page.
  const roots = await api("tree/document/root?skip=0&take=200");
  for (const root of roots.body?.items ?? []) {
    const hit = root.id === homeKey ? await search(root.id, 0) : await search(root.id, 0);
    if (hit) return hit;
  }
  throw new Error("this website has no Header node, so there is no header design to configure");
}

/** Writes one value on a document and publishes it, so the front end serves the change. */
async function writeAndPublish(api, id, alias, value) {
  const document = (await api(`document/${id}`)).body;
  const values = document.values
    .filter((v) => v.alias !== alias)
    .concat(value === null ? [] : [{ editorAlias: "Umbraco.Plain.Json", culture: null, segment: null, alias, value }]);
  const saved = await api(`document/${id}`, {
    method: "PUT",
    data: { values, variants: document.variants.map((v) => ({ culture: v.culture, segment: v.segment, name: v.name })) },
  });
  expect(saved.ok, `saving ${alias} failed: ${saved.status} ${JSON.stringify(saved.body)}`).toBe(true);
  const published = await api(`document/${id}/publish`, { method: "PUT", data: { publishSchedules: [{ culture: null }] } });
  expect(published.ok, `publishing the header failed: ${published.status} ${JSON.stringify(published.body)}`).toBe(true);
}

/** Opens the website's header for editing and restores whatever it held when the test is done. */
async function withHeaderDesign(page, design, body) {
  const { api } = await signIn(page);
  const site = await siteUnderTest(api);
  const node = await headerNode(api, site.homeKey);
  const before = (await api(`document/${node.id}`)).body.values.find((v) => v.alias === "headerDesign")?.value ?? null;
  await writeAndPublish(api, node.id, "headerDesign", design);
  try {
    await body();
  } finally {
    await writeAndPublish(api, node.id, "headerDesign", before);
  }
}

const toggle = (page) => page.locator(".umbfy-header__menu-toggle[data-umbfy-nav-toggle]");
const panel = (page) => page.locator("#umbfy-mobile-nav[data-umbfy-mobile-nav]");
const activeLabel = (page) =>
  page.evaluate(() => {
    const el = document.activeElement;
    return el ? `${el.tagName.toLowerCase()}.${el.className}`.trim() : "";
  });

test.describe("Phone menu and bottom dock (#270)", () => {
  test.use({ viewport: PHONE });

  test("the burger opens a modal drawer, Escape closes it and focus comes back @critical", async ({ page }) => {
    const { status, errors } = await open(page, "/");
    expect(status).toBe(200);
    expect(errors).toEqual([]);

    const button = toggle(page);
    await expect(button, "no menu button on a phone-sized screen").toBeVisible();
    await expect(button).toHaveAttribute("aria-expanded", "false");
    await expect(button).toHaveAttribute("aria-controls", "umbfy-mobile-nav");
    await expect(panel(page)).toBeHidden();

    await button.click();
    await expect(panel(page)).toBeVisible();
    await expect(button).toHaveAttribute("aria-expanded", "true");
    const dialog = panel(page).locator("[role='dialog']");
    await expect(dialog).toHaveAttribute("aria-modal", "true");
    await expect(dialog).toHaveAttribute("aria-label", /.+/);
    // The page behind a modal drawer does not scroll.
    await expect(page.locator("html")).toHaveClass(/umbfy-nav-open/);
    // Focus moved into the drawer, so a keyboard visitor is where the menu is.
    expect(await page.evaluate(() => document.querySelector("[data-umbfy-mobile-nav]")?.contains(document.activeElement)))
      .toBe(true);

    await page.keyboard.press("Escape");
    await expect(panel(page)).toBeHidden();
    await expect(button).toHaveAttribute("aria-expanded", "false");
    await expect(page.locator("html")).not.toHaveClass(/umbfy-nav-open/);
    expect(await activeLabel(page), "focus did not return to the button that opened the drawer")
      .toContain("umbfy-header__menu-toggle");
  });

  test("Tab stays inside the open drawer", async ({ page }) => {
    await open(page, "/");
    await toggle(page).click();
    await expect(panel(page)).toBeVisible();

    const ends = await page.evaluate(() => {
      const root = document.querySelector("[data-umbfy-mobile-nav]");
      const focusable = Array.from(root.querySelectorAll("a[href],button:not([disabled])"))
        .filter((el) => el.offsetParent !== null);
      const mark = (el) => (el ? `${el.tagName.toLowerCase()}|${el.textContent.trim().slice(0, 30)}` : "");
      return { count: focusable.length, first: mark(focusable[0]), last: mark(focusable[focusable.length - 1]) };
    });
    expect(ends.count, "an open drawer with nothing focusable is a trap of the wrong kind").toBeGreaterThan(1);

    const focusedMark = () =>
      page.evaluate(() => {
        const el = document.activeElement;
        return el ? `${el.tagName.toLowerCase()}|${el.textContent.trim().slice(0, 30)}` : "";
      });

    // From the last control, Tab wraps to the first instead of leaving for the page behind.
    await page.evaluate(() => {
      const root = document.querySelector("[data-umbfy-mobile-nav]");
      const focusable = Array.from(root.querySelectorAll("a[href],button:not([disabled])"))
        .filter((el) => el.offsetParent !== null);
      focusable[focusable.length - 1].focus();
    });
    await page.keyboard.press("Tab");
    expect(await focusedMark(), "Tab left the drawer at its last control").toBe(ends.first);

    // And Shift+Tab from the first wraps back to the last.
    await page.keyboard.press("Shift+Tab");
    expect(await focusedMark(), "Shift+Tab left the drawer at its first control").toBe(ends.last);
  });

  test("a submenu in the drawer is a disclosure, and Escape closes the drawer around it", async ({ page }) => {
    await open(page, "/");
    await toggle(page).click();
    const submenu = panel(page).locator("[data-umbfy-submenu-toggle]").first();
    const count = await panel(page).locator("[data-umbfy-submenu-toggle]").count();
    test.skip(count === 0, "this website's menu has no nested entries to disclose");

    await expect(submenu).toHaveAttribute("aria-expanded", "false");
    const children = panel(page).locator(`#${await submenu.getAttribute("aria-controls")}`);
    await expect(children).not.toBeVisible();
    await submenu.click();
    await expect(submenu).toHaveAttribute("aria-expanded", "true");
    await expect(children).toBeVisible();

    await page.keyboard.press("Escape");
    await expect(panel(page)).toBeHidden();
  });

  test("the bottom dock follows the header design, and drives the same menu", async ({ page }) => {
    // Whether a dock is on is the website's own setting (shipped off; Sk095BottomDockTests owns that default),
    // so the test records what this website renders now and requires the same again once it has put it back.
    await open(page, "/");
    const docksBefore = await page.locator("[data-umbfy-dock]").count();

    await withHeaderDesign(page, { dock: "always", dockMenu: "both" }, async () => {
      await open(page, "/");
      const dock = page.locator("nav[data-umbfy-dock]");
      await expect(dock).toBeVisible();
      await expect(dock).toHaveAttribute("aria-label", /.+/);

      // The dock reads the website's own menu: its links are header links, not a second set of entries.
      const headerLinks = new Set(await page.locator("#umbfy-primary-nav a.umbfy-nav__link").evaluateAll(
        (nodes) => nodes.map((n) => n.getAttribute("href")),
      ));
      const dockLinks = await dock.locator("a.umbfy-dock__link").evaluateAll((nodes) => nodes.map((n) => n.getAttribute("href")));
      expect(dockLinks.length, "a dock with no entries is not a dock").toBeGreaterThan(0);
      for (const href of dockLinks) expect([...headerLinks], `the dock invented the entry ${href}`).toContain(href);

      // Its Menu entry is a second toggle for the one panel, and focus comes back to it rather than to the header.
      const dockMenu = dock.locator("button[data-umbfy-nav-toggle]");
      await expect(dockMenu).toHaveAttribute("aria-controls", "umbfy-mobile-nav");
      await expect(dockMenu).toHaveAttribute("aria-expanded", "false");
      await dockMenu.click();
      await expect(panel(page)).toBeVisible();
      await expect(dockMenu).toHaveAttribute("aria-expanded", "true");
      await expect(toggle(page), "both toggles report the same panel's state").toHaveAttribute("aria-expanded", "true");
      await page.keyboard.press("Escape");
      await expect(panel(page)).toBeHidden();
      expect(await activeLabel(page), "focus did not return to the dock entry that opened the drawer")
        .toContain("umbfy-dock__link");

      // Five entries on a 390px screen: each label is cut to its share of the bar rather than running into
      // the one beside it (#270).
      const boxes = await dock.locator(".umbfy-dock__label").evaluateAll((nodes) =>
        nodes.map((n) => { const r = n.getBoundingClientRect(); return { left: r.left, right: r.right, text: n.textContent.trim() }; }));
      for (let i = 1; i < boxes.length; i += 1) {
        expect(boxes[i].left, `"${boxes[i - 1].text}" and "${boxes[i].text}" overlap in the dock`)
          .toBeGreaterThanOrEqual(boxes[i - 1].right - 0.5);
      }

      // The stylesheet keeps room for the bar, with the phone's safe area added to it.
      const reserve = await page.evaluate(() =>
        getComputedStyle(document.documentElement).getPropertyValue("--umbfy-dock-reserve").trim());
      expect(reserve, "no room is reserved below the page for the dock").not.toBe("");
    });

    await open(page, "/");
    await expect(page.locator("[data-umbfy-dock]"), "the header design was not put back as it was")
      .toHaveCount(docksBefore);
  });

  test("a dock set to the phone is not on a desktop screen", async ({ page }) => {
    await withHeaderDesign(page, { dock: "phone" }, async () => {
      await open(page, "/");
      const dock = page.locator("nav[data-umbfy-dock]");
      await expect(dock).toHaveClass(/umbfy-dock--phone/);
      await expect(dock).toBeVisible();

      await page.setViewportSize({ width: 1440, height: 900 });
      await expect(dock, "a phone dock stayed on screen at 1440px").toBeHidden();
      await page.setViewportSize(PHONE);
      await expect(dock).toBeVisible();
    });
  });
});
