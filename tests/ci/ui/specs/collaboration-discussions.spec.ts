import { test, expect } from "@playwright/test";
import { login, openDocument } from "../helpers/backoffice.js";
import { capture, readSeed } from "../helpers/evidence.js";

test("Collaboration discussions persist across a reload", async ({ page }, testInfo) => {
  const seed = await readSeed();
  expect(seed.packages.find(p => p.id === "UMBFY.Umbraco.Collaboration")?.version)
    .toMatch(/^2\.0\.0-preview\.1/);
  const manifest = await page.request.get("/App_Plugins/UMBFY.Collaboration/umbraco-package.json");
  expect(manifest.status(), "published Collaboration manifest must be served").toBe(200);
  expect((await manifest.json()).version).toBe("2.0.0-preview.1");
  const entrypoint = await page.request.get("/App_Plugins/UMBFY.Collaboration/umbfy-collaboration.js");
  expect(entrypoint.status(), "published Collaboration bundle must be served").toBe(200);
  await login(page);
  await openDocument(page, seed.articleKey);
  const tab = page.getByRole("tab", { name: "Discussions", exact: true });
  await expect(tab, "native Discussions workspace tab must be registered").toBeVisible();
  await tab.click();

  const view = page.locator("umbfy-collaboration-discussions");
  await expect(view).toBeVisible();
  await expect(view.getByText("No discussions match this filter.")).toBeVisible();
  await capture(page, testInfo, "empty");

  const body = "Please review the article introduction before publishing.";
  const reply = "Review completed. The introduction is ready.";
  await view.locator('uui-textarea[label="Start a discussion"] textarea').fill(body);
  const start = view.locator('uui-button[label="Post discussion"]');
  await expect(start).toBeEnabled();
  const discussionResponse = page.waitForResponse(r =>
    r.request().method() === "POST" && r.url().includes("/collaboration/discussions/content/"));
  await start.click();
  expect((await discussionResponse).ok(), "create discussion API response").toBe(true);
  await view.locator("button.thread").filter({ hasText: body }).click();
  await expect(view.getByText("No replies yet.")).toBeVisible();

  await view.locator('uui-textarea[label="Write a reply"] textarea').fill(reply);
  const replyResponse = page.waitForResponse(r =>
    r.request().method() === "POST" && r.url().includes("/collaboration/discussions/content/") && r.url().endsWith("/replies"));
  await view.locator('uui-button[label="Post reply"]').click();
  expect((await replyResponse).ok(), "reply API response").toBe(true);
  await expect(view.getByText(reply, { exact: true })).toBeVisible();
  await capture(page, testInfo, "discussion-and-reply");

  await page.reload();
  await view.locator("button.thread").filter({ hasText: body }).click();
  await expect(view.getByText(reply, { exact: true })).toBeVisible();
  const resolve = page.waitForResponse(r =>
    r.request().method() === "PUT" && r.url().includes("/collaboration/discussions/content/") && r.url().endsWith("/resolution"));
  await view.locator('uui-button[label="Resolve discussion"]').click();
  expect((await resolve).status()).toBe(204);
  await expect(view.getByText("No discussions match this filter.")).toBeVisible();
  await view.locator("select").selectOption("resolved");
  await view.locator("button.thread").filter({ hasText: body }).click();
  await expect(view.getByText(reply, { exact: true })).toBeVisible();
  await expect(view.locator('uui-button[label="Reopen discussion"]')).toBeVisible();
  await capture(page, testInfo, "resolved");
});
