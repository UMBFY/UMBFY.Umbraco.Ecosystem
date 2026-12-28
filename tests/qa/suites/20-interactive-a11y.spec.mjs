import { test, expect } from "@playwright/test";
import { signIn, siteUnderTest, showcaseUrls } from "../lib/backoffice.mjs";
import { siteOrigin } from "../lib/site.mjs";

/**
 * V1 issue #268, the half of the accessibility gate axe cannot measure: operating the interactive components
 * with the keyboard alone, and the ARIA state a screen reader reads while you do it.
 *
 * The pages come from the website itself — every Component Showcase page is fetched once and indexed by the
 * markup hook each pattern uses — so a pattern that no page demonstrates fails the run with that as its
 * reason. Nothing is skipped quietly.
 */
const PATTERNS = {
  tabs: "[data-umbfy-tabs]",
  carousel: "[data-umbfy-carousel]",
  lightbox: "[data-umbfy-lightbox]",
  accordion: "details.umbfy-accordion__item, .umbfy-accordion details, details",
};

let index = null;

/** Every showcase page, grouped by the patterns its markup contains. */
async function discover(page) {
  if (index) return index;
  const { api } = await signIn(page);
  const site = await siteUnderTest(api);
  const urls = await showcaseUrls(api, site.homeKey);
  expect(urls.size, "no showcase pages to audit").toBeGreaterThan(0);

  const found = { tabs: [], carousel: [], lightbox: [], accordion: [] };
  for (const path of urls.values()) {
    const response = await page.request.get(`${siteOrigin()}${path}`, { failOnStatusCode: false });
    if (response.status() !== 200) continue;
    const html = await response.text();
    if (html.includes("data-umbfy-tabs")) found.tabs.push(path);
    if (html.includes("data-umbfy-carousel")) found.carousel.push(path);
    if (html.includes("data-umbfy-lightbox")) found.lightbox.push(path);
    if (/<details[\s>]/.test(html)) found.accordion.push(path);
  }

  index = found;
  return index;
}

/** The first page demonstrating a pattern; failing here is the "reported, not skipped" case. */
async function pageFor(page, pattern) {
  const found = await discover(page);
  const paths = found[pattern];
  expect(paths.length, `no Component Showcase page demonstrates ${pattern}, so it cannot be audited`)
    .toBeGreaterThan(0);
  return paths[0];
}

const focusedMark = (page) =>
  page.evaluate(() => {
    const el = document.activeElement;
    return el ? `${el.tagName.toLowerCase()}|${(el.getAttribute("aria-label") ?? el.textContent ?? "").trim().slice(0, 40)}` : "";
  });

test.describe("Keyboard and ARIA on the interactive components (#268)", () => {
  test("tabs: arrow keys, Home and End move the selection, and only the chosen panel is shown @critical", async ({ page }) => {
    await page.goto(`${siteOrigin()}${await pageFor(page, "tabs")}`, { waitUntil: "domcontentloaded" });
    const group = page.locator(PATTERNS.tabs).first();
    const tabs = group.locator('[role="tab"]');
    const count = await tabs.count();
    expect(count, "a tab set with one tab proves nothing").toBeGreaterThan(1);

    await expect(group.locator('[role="tablist"]')).toHaveCount(1);
    // Roving tabindex: one stop for the whole set.
    await expect(tabs.filter({ has: page.locator(":scope") }).and(page.locator('[tabindex="0"]'))).toHaveCount(1);

    await tabs.first().focus();
    await expect(tabs.first()).toHaveAttribute("aria-selected", "true");
    const panelOf = async (i) => page.locator(`#${await tabs.nth(i).getAttribute("aria-controls")}`);
    await expect(await panelOf(0)).toBeVisible();

    await page.keyboard.press("ArrowRight");
    await expect(tabs.nth(1)).toBeFocused();
    await expect(tabs.nth(1)).toHaveAttribute("aria-selected", "true");
    await expect(tabs.first()).toHaveAttribute("aria-selected", "false");
    await expect(await panelOf(1)).toBeVisible();
    await expect(await panelOf(0)).toBeHidden();

    await page.keyboard.press("End");
    await expect(tabs.nth(count - 1)).toHaveAttribute("aria-selected", "true");
    await page.keyboard.press("Home");
    await expect(tabs.first()).toHaveAttribute("aria-selected", "true");
  });

  test("accordion: a panel opens from the keyboard and reports whether it is open", async ({ page }) => {
    await page.goto(`${siteOrigin()}${await pageFor(page, "accordion")}`, { waitUntil: "domcontentloaded" });
    const item = page.locator("details").first();
    const summary = item.locator("summary").first();
    await expect(summary).toBeVisible();

    const openState = () => item.evaluate((el) => el.open);
    const before = await openState();
    await summary.focus();
    await expect(summary).toBeFocused();
    await page.keyboard.press("Enter");
    expect(await openState(), "Enter on the summary did not toggle the panel").toBe(!before);
    await page.keyboard.press("Enter");
    expect(await openState()).toBe(before);
  });

  test("carousel: its controls are real buttons, named, reachable and they move the track", async ({ page }) => {
    // umbfy-enhance.js imports the carousel script after the document has loaded, and until it runs the controls
    // are hidden: wait for the page's scripts, or a cold host makes this a race the visitor never sees.
    await page.goto(`${siteOrigin()}${await pageFor(page, "carousel")}`, { waitUntil: "networkidle" });
    const carousel = page.locator(PATTERNS.carousel).first();
    const next = carousel.locator("[data-umbfy-carousel-next]");
    const prev = carousel.locator("[data-umbfy-carousel-prev]");
    await expect(next).toHaveCount(1);
    await expect(prev).toHaveCount(1);
    for (const control of [prev, next]) {
      await expect(control).toHaveJSProperty("tagName", "BUTTON");
      expect((await control.getAttribute("aria-label")) ?? (await control.innerText()).trim(),
        "a carousel control with no accessible name").toBeTruthy();
    }

    const track = carousel.locator("ul").first();
    const left = () => track.evaluate((el) => el.scrollLeft);
    const slack = () => track.evaluate((el) => el.scrollWidth - el.clientWidth);
    if ((await slack()) < 40) {
      // A wide screen fits the track, or all but a few pixels of it, so a press would barely move it.
      // Narrow the window rather than skip: the behaviour under test is the one a phone gets.
      await page.setViewportSize({ width: 390, height: 844 });
      await expect.poll(slack, { message: "the carousel does not scroll at any width" }).toBeGreaterThan(40);
    }

    // The track scrolls smoothly, so every reading waits for it to stop moving first: a value taken mid-scroll
    // is not where the press left it.
    const settle = async () => {
      let last = -1;
      await expect.poll(async () => {
        const now = await left();
        const same = now === last;
        last = now;
        return same;
      }, { intervals: [120, 120, 120, 200, 200, 300], message: "the carousel never stopped scrolling" }).toBe(true);
      return last;
    };

    await expect(next, "the carousel controls are still hidden at a width where the track scrolls").toBeVisible();
    await next.focus();
    await expect(next).toBeFocused();
    await page.keyboard.press("Enter");
    const forward = await settle();
    expect(forward, "the next control did not move the track").toBeGreaterThan(40);

    await expect(prev).toBeEnabled();
    await prev.click();
    const back = await settle();
    expect(back, "the previous control did not move the track back").toBeLessThan(forward);
  });

  test("lightbox: Enter opens it, focus lands inside, Escape closes it and focus returns", async ({ page }) => {
    // Until umbfy-lightbox.js has run, Enter on the link opens the picture itself, which is the right behaviour
    // without JavaScript: wait for the page's scripts before testing the viewer.
    await page.goto(`${siteOrigin()}${await pageFor(page, "lightbox")}`, { waitUntil: "networkidle" });
    const zoom = page.locator("a[data-umbfy-lightbox-item]").first();
    await expect(zoom).toHaveCount(1);

    await zoom.focus();
    await expect(zoom).toBeFocused();
    await page.keyboard.press("Enter");

    const dialog = page.locator("dialog[open]");
    await expect(dialog, "Enter on a gallery image did not open the viewer").toBeVisible();
    await expect(dialog).toHaveAttribute("aria-label", /.+/);
    expect(await page.evaluate(() => document.querySelector("dialog[open]")?.contains(document.activeElement)),
      "the viewer opened without taking focus").toBe(true);
    const named = await focusedMark(page);
    expect(named, "the control focus lands on has no accessible name").not.toBe("");

    // Arrow keys move through the gallery without leaving the viewer.
    await page.keyboard.press("ArrowRight");
    await expect(dialog).toBeVisible();

    await page.keyboard.press("Escape");
    await expect(dialog).toBeHidden();
    expect(await page.evaluate(() => document.activeElement?.matches("a[data-umbfy-lightbox-item]") ?? false),
      "focus did not return to the image that opened the viewer").toBe(true);
  });
});
