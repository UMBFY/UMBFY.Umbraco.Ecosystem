import { test, expect } from "@playwright/test";
import { randomUUID } from "node:crypto";
import { login, openDocument, readRememberedBearer } from "../helpers/backoffice.js";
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

test("Collaboration mentions and replies reach the correct inbox", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  await login(page);
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const email = "ci-collaboration-editor@umbfy.test";
  const password = "Ci!9a" + randomUUID();
  const created = await page.request.post("/umbraco/management/api/v1/user", {
    headers, data: { email, userName: email, name: "CI Collaboration Editor",
      userGroupIds: [{ id: "44dc260e-b4d4-4dd9-9081-eec5598f1641" }] },
  });
  expect(created.ok(), "create disposable second editor").toBe(true);
  const editorId = created.headers()["umb-generated-resource"];
  expect(editorId, "created editor key").toBeTruthy();
  const changed = await page.request.post("/umbraco/management/api/v1/user/" + editorId + "/change-password", {
    headers, data: { newPassword: password },
  });
  expect(changed.ok(), "set disposable editor password").toBe(true);

  await openDocument(page, seed.articleKey);
  await page.getByRole("tab", { name: "Discussions", exact: true }).click();
  const view = page.locator("umbfy-collaboration-discussions");
  const message = "Please validate the updated article.";
  await view.locator('uui-textarea[label="Start a discussion"] textarea').fill(message);
  const picker = view.locator("umbfy-discussion-mention-picker").last();
  await picker.locator("summary").click();
  await picker.locator('uui-input[label="Search editors by name"] input').fill("CI Collaboration Editor");
  await picker.locator('uui-button[label="Search editors"]').click();
  await picker.locator('uui-button[label="Mention CI Collaboration Editor"]').click();
  await expect(picker.locator('uui-button[label="Remove mention CI Collaboration Editor"]')).toBeVisible();
  await capture(page, testInfo, "mention-picker");
  const posted = page.waitForResponse(r => r.request().method() === "POST" && r.url().includes("/collaboration/discussions/content/"));
  await view.locator('uui-button[label="Post discussion"]').click();
  expect((await posted).ok()).toBe(true);

  const editorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const editor = await editorContext.newPage();
    await login(editor, { email, password });
    await editor.goto("/umbraco/section/content/dashboard/collaboration-inbox");
    const inbox = editor.locator("umbfy-collaboration-inbox");
    await expect(inbox.getByText("You were mentioned", { exact: true })).toBeVisible();
    await expect(inbox.getByText(seed.articleName + " · Content")).toBeVisible();
    await capture(editor, testInfo, "recipient-inbox");
    await inbox.locator('uui-button[label="Mark read"]').click();
    await expect(inbox.locator('uui-button[label="Mark unread"]')).toBeVisible();
    await editor.reload();
    await expect(inbox.locator('uui-button[label="Mark unread"]')).toBeVisible();
    await inbox.locator('uui-button[label="Mark unread"]').click();
    await expect(inbox.locator('uui-button[label="Mark read"]')).toBeVisible();

    await inbox.locator('uui-button[label="Open discussion"]').click();
    const editorView = editor.locator("umbfy-collaboration-discussions");
    await expect(editorView.locator("uui-box").filter({ hasText: message }).last()).toBeVisible();
    await expect(editorView.locator('uui-textarea[label="Write a reply"]')).toBeVisible();
    await editorView.locator('uui-textarea[label="Write a reply"] textarea').fill("The article has been validated.");
    await editorView.locator('uui-button[label="Post reply"]').click();
    await expect(editorView.getByText("The article has been validated.", { exact: true })).toBeVisible();

    await page.goto("/umbraco/section/content/dashboard/collaboration-inbox");
    const adminInbox = page.locator("umbfy-collaboration-inbox");
    await expect(adminInbox.getByText("New reply to your discussion", { exact: true })).toBeVisible();
    await expect(adminInbox.getByText("You were mentioned", { exact: true })).toHaveCount(0);
    await capture(page, testInfo, "reply-inbox");
    await adminInbox.locator('uui-button[label="Dismiss notification"]').click();
    await expect(adminInbox.getByText("You're all caught up.")).toBeVisible();
    await page.reload();
    await expect(adminInbox.getByText("You're all caught up.")).toBeVisible();
  } finally {
    await editorContext.close();
  }
});
