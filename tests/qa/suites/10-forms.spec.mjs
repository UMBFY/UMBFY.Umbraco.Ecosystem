import { test, expect } from "@playwright/test";
import { open } from "../lib/site.mjs";
import { signIn } from "../lib/backoffice.mjs";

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

  // #268, anti-spam, measured on the real endpoint: a bot that fills the hidden field is told it worked and nothing
  // is stored, and a visitor who keeps sending is refused with 429. The check deletes every enquiry it creates.
  test("a filled honeypot stores nothing, and a visitor who keeps sending is refused", async ({ page, browser }) => {
    test.setTimeout(180_000);
    const admin = await browser.newPage({ ignoreHTTPSErrors: true });
    const { api } = await signIn(admin);
    const keys = async () => new Set(((await api("umbfy/starter-kit/starter-sites/submissions?take=200")).body?.items ?? []).map((i) => i.key));
    const before = await keys();

    try {
      await open(page, "/contact/");
      const form = page.locator("form[data-umbfy-contact-form]").first();
      await expect(form, "the contact page renders no contact form").toBeAttached();
      const action = new URL(await form.getAttribute("action"), page.url()).href;
      const fields = Object.fromEntries(await form.locator("input[type=hidden]").evaluateAll(
        (els) => els.map((e) => [e.name, e.value])));
      const valid = { ...fields, name: "QA rate limit", email: "qa-rate-limit@example.test", message: "UMBFY QA: anti-spam check.", consent: "true", website: "" };
      await page.waitForTimeout(4_000); // the signed timing token refuses a form sent sooner than a person could fill it in
      const send = (data) => page.request.post(action, { form: data, headers: { accept: "application/json" }, maxRedirects: 0 });

      const bot = await send({ ...valid, website: "https://spam.example" });
      expect(bot.status(), "a filled honeypot must look like success to the bot").toBe(200);
      const afterBot = await keys();
      expect([...afterBot].filter((k) => !before.has(k)), "a filled honeypot stored an enquiry").toEqual([]);

      const statuses = [];
      for (let i = 0; i < 25 && !statuses.includes(429); i++) {
        statuses.push((await send(valid)).status());
      }
      test.info().annotations.push({ type: "posts", description: statuses.join(" ") });
      console.log(`contact form posts from one visitor: ${statuses.join(" ")}`);
      expect(statuses.filter((s) => s >= 500), `server errors: ${statuses}`).toEqual([]);
      expect(statuses, "25 posts from one visitor were never refused").toContain(429);
      expect(statuses.slice(0, -1).every((s) => s === 200), `before the refusal: ${statuses}`).toBe(true);
    } finally {
      for (const key of [...(await keys())].filter((k) => !before.has(k))) {
        await api(`umbfy/starter-kit/starter-sites/submissions/${key}`, { method: "DELETE" });
      }
      await admin.close();
    }
  });
});
