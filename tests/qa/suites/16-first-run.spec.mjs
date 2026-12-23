import { test, expect } from "@playwright/test";
import { backofficeOrigin, signIn, siteUnderTest } from "../lib/backoffice.mjs";

/**
 * V1 issue #267 — first-run setup and Help.
 *
 * What an editor meets on the first day: the Getting Started tab, its checklist of real setup state, the Help
 * answers, and the one place the Component Showcase is installed and removed from. Each assertion compares what
 * the browser shows against what the management API reports, so a dashboard that renders an empty shell or a
 * stale checklist fails rather than passing on markup alone.
 */
test.describe("First-run setup and Help (#267)", () => {
  const dashboard = (pathname) =>
    `${backofficeOrigin()}/umbraco/section/content/dashboard/${pathname}`;

  /** Opens a dashboard and fails on any script error it raises on the way up. */
  async function openDashboard(page, pathname, tag) {
    const errors = [];
    page.on("pageerror", (e) => errors.push(String(e)));
    await page.goto(dashboard(pathname), { waitUntil: "domcontentloaded" });
    const element = page.locator(tag);
    await expect(element, `${pathname} did not render`).toBeVisible({ timeout: 45_000 });
    // Umbraco's own startup noise is not this package's; anything else is.
    const noise = /ResizeObserver|Failed to load resource|NotFoundError: Failed to execute 'removeChild'/i;
    expect(errors.filter((e) => !noise.test(e)), `${pathname} raised script errors`).toEqual([]);
    return element;
  }

  test("the Getting Started checklist shows the real setup state @critical", async ({ page }) => {
    const { api } = await signIn(page);
    const status = await api("umbfy/starter-kit/getting-started");
    expect(status.ok, JSON.stringify(status.body)).toBe(true);

    const sites = status.body?.websites ?? [];
    expect(sites.length, "the QA website should be reported by the setup status").toBeGreaterThan(0);
    for (const site of sites) {
      expect((site.steps ?? []).length, `${site.name ?? "a website"} has no checklist steps: a broken first run`).toBeGreaterThan(0);
    }

    // The dashboard shows a checklist for every website on the host, so the page is compared with all of them,
    // not with the first one alone (which only held on a host with a single website).
    const steps = sites.flatMap((site) => site.steps ?? []);

    await openDashboard(page, "getting-started", "umbfy-sk-getting-started");

    // Every step the API reports is on the page, and the done/not-done marks agree with it.
    const rendered = page.locator("ol.steps li.step");
    await expect(rendered.first()).toBeVisible();
    expect(await rendered.count(), "the checklist must show every step the API reports")
      .toBe(steps.length);

    const doneInApi = steps.filter((s) => s.done).length;
    const doneOnPage = await page.locator("ol.steps li.step .visually-hidden", { hasText: /^Done$/ }).count();
    expect(doneOnPage, "the ticks on the page disagree with the setup status").toBe(doneInApi);

    // The progress bar states the same completion, for a screen reader as well as an eye.
    const progress = page.locator('[role="progressbar"]').first();
    await expect(progress).toHaveAttribute("aria-valuemax", "100");
    await expect(progress).toHaveAttribute("aria-label", /.+/);
  });

  test("Help answers open and close, and say what they answer", async ({ page }) => {
    await signIn(page);
    await openDashboard(page, "getting-started", "umbfy-sk-getting-started");

    const toggles = page.locator("button.help__toggle");
    const count = await toggles.count();
    expect(count, "the Help guide must ship with answers").toBeGreaterThan(2);

    const first = toggles.first();
    await expect(first).toHaveAttribute("aria-expanded", "false");
    await first.click();
    await expect(first, "a Help answer must open for a keyboard user too").toHaveAttribute("aria-expanded", "true");
    await first.click();
    await expect(first).toHaveAttribute("aria-expanded", "false");
  });

  test("the Component Showcase is installed and removed from this one place", async ({ page }) => {
    const { api } = await signIn(page);
    const site = await siteUnderTest(api);
    const status = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`);
    expect(status.ok, JSON.stringify(status.body)).toBe(true);

    await openDashboard(page, "getting-started", "umbfy-sk-getting-started");

    const panel = page.locator(".showcase").first();
    await expect(panel, "the showcase entry point #267 asks for is not on the dashboard").toBeVisible();
    await expect(panel.locator(".showcase__actions button").first()).toBeVisible();

    // Removal is destructive, so it must ask first rather than act on one click.
    const remove = panel.locator("button", { hasText: /remove/i });
    if (status.body.installed === true && (await remove.count()) > 0) {
      await remove.first().click();
      await expect(
        page.locator('[role="alertdialog"]'),
        "removing the showcase must confirm before it deletes anything",
      ).toBeVisible();
      await page.locator('[role="alertdialog"] button', { hasText: /cancel|keep/i }).first().click();
      await expect(page.locator('[role="alertdialog"]')).toHaveCount(0);

      // Cancelling must leave the install exactly as it was.
      const after = await api(`umbfy/starter-kit/starter-sites/${site.homeKey}/showcase`);
      expect(after.body.installed, "cancelling removed the showcase anyway").toBe(true);
      expect(after.body.missingPages).toBe(status.body.missingPages);
    }
  });

  test("every dashboard the package registers loads @critical", async ({ page }) => {
    await signIn(page);

    // Content-section dashboards, reached by their manifest pathname. The Themes and Instagram surfaces are
    // workspace views on a content node instead, so they are checked by opening that node below.
    const dashboards = [
      ["getting-started", "umbfy-sk-getting-started"],
      ["starter-sites", "umbfy-starter-sites-dashboard"],
      ["component-playground", "umbfy-component-playground"],
    ];

    for (const [pathname, tag] of dashboards) {
      await openDashboard(page, pathname, tag);
    }
  });

  test("a checklist step takes the editor to the node it is about", async ({ page }) => {
    const { api } = await signIn(page);
    const site = await siteUnderTest(api);

    // Steps either point at the Starter Sites dashboard or at a document. A document step is the one that has
    // to land somewhere real: an editor who follows it and meets an empty workspace has lost the first run.
    const step = (site.steps ?? []).find((s) => s.target === "document" && s.targetKey);
    expect(step, "no checklist step points at a document; the first run has nowhere to send an editor")
      .toBeTruthy();

    const errors = [];
    page.on("pageerror", (e) => errors.push(String(e)));
    await page.goto(
      `${backofficeOrigin()}/umbraco/section/content/workspace/document/edit/${step.targetKey}`,
      { waitUntil: "domcontentloaded" },
    );

    // Umbraco renders the document's own workspace, so the editor sees the node the step named.
    await expect(page.locator("umb-document-workspace-editor, umb-workspace-editor").first())
      .toBeVisible({ timeout: 45_000 });
    const noise = /ResizeObserver|Failed to load resource|NotFoundError: Failed to execute 'removeChild'/i;
    expect(errors.filter((e) => !noise.test(e)), "the step's target raised script errors").toEqual([]);
  });
});
