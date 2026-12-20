import { test, expect } from "@playwright/test";
import { open } from "../lib/site.mjs";

/**
 * The only places a visitor types into the site: the contact page and the newsletter sign-up in the footer.
 * Neither is a Block Grid component, so neither has a showcase page — they are tested where they live.
 */
test.describe("Forms", () => {
  const unlabelled = (form) => form.locator("input:not([type=hidden]):not([type=submit]), textarea, select").evaluateAll((els) =>
    els.filter((e) => !e.getAttribute("aria-label")
      && !e.getAttribute("placeholder")
      && !(e.id && e.ownerDocument.querySelector(`label[for="${e.id}"]`))
      && !e.closest("label")).map((e) => e.getAttribute("name") ?? e.tagName));

  test("the contact page renders a labelled form with an anti-forgery token @critical", async ({ page }) => {
    const { status, errors } = await open(page, "/contact/");
    expect(status, "/contact/").toBe(200);
    expect(errors).toEqual([]);

    const form = page.locator("form").first();
    await expect(form, "the contact page renders no form").toBeVisible();
    expect(await unlabelled(form), "fields with no label, aria-label or placeholder").toEqual([]);
    // Umbraco's own anti-forgery token: a posted form without it is rejected, so its absence is a defect.
    await expect(form.locator("input[name='__RequestVerificationToken']")).toHaveCount(1);
    await expect(form.locator("[required]").first(), "no field is marked required").toBeAttached();
  });

  test("an invalid e-mail address is refused before anything is sent", async ({ page }) => {
    await open(page, "/contact/");
    const email = page.locator("form input[type=email]").first();
    await expect(email, "the contact form has no e-mail field").toBeVisible();
    await email.fill("not-an-address");
    const valid = await email.evaluate((e) => e.checkValidity());
    expect(valid, "the e-mail field accepts an address that is not one").toBe(false);
  });

  test("the newsletter sign-up in the footer is labelled", async ({ page }) => {
    await open(page, "/");
    const footer = page.locator("footer, .umbfy-footer").first();
    const form = footer.locator("form").first();
    if (await form.count() === 0) {
      // Reported rather than skipped: this website's footer carries no sign-up, which is a valid setup.
      test.info().annotations.push({ type: "not applicable", description: "this website's footer has no newsletter sign-up" });
      return;
    }
    expect(await unlabelled(form), "unlabelled newsletter fields").toEqual([]);
  });
});
