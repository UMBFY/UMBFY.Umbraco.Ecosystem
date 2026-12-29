import { test, expect, type Locator, type Page } from "@playwright/test";
import { login, openDocument, readRememberedBearer, summaryField } from "../helpers/backoffice.js";
import { capture, readSeed, type SeedManifest } from "../helpers/evidence.js";

function scenarioEditor(seed: SeedManifest, scenario: string) {
  const editor = seed.collaborationEditors?.[scenario];
  const password = process.env.UMBFY_CI_COLLABORATION_EDITOR_PASSWORD;
  if (!editor?.email || !editor.key || !password)
    throw new Error("Missing disposable Collaboration editor fixture: " + scenario);
  return { ...editor, password };
}

test("Collaboration discussions persist across a reload", async ({ page }, testInfo) => {
  const seed = await readSeed();
  const editors = seed.collaborationEditors ?? {};
  expect(Object.keys(editors).sort()).toEqual(["arabic", "deadlines", "english", "fieldRequests", "mentions", "reminders", "tasks"]);
  expect(new Set(Object.values(editors).map(editor => editor.key)).size).toBe(7);
  for (const editor of Object.values(editors)) {
    expect(editor.key).toMatch(/^[0-9a-f-]{36}$/i);
    expect(editor.email).toMatch(/@umbfy\.test$/);
  }
  const version = seed.packages.find(p => p.id === "UMBFY.Umbraco.Collaboration")?.version.split("+")[0];
  expect(version).toMatch(/^2\.\d+\.\d+(?:-[0-9A-Za-z.-]+)?$/);
  const manifest = await page.request.get("/App_Plugins/UMBFY.Collaboration/umbraco-package.json");
  expect(manifest.status(), "published Collaboration manifest must be served").toBe(200);
  expect((await manifest.json()).version).toBe(version);
  const entrypoint = await page.request.get("/App_Plugins/UMBFY.Collaboration/umbfy-collaboration.js");
  expect(entrypoint.status(), "published Collaboration bundle must be served").toBe(200);
  await login(page);
  await openDocument(page, seed.articleKey);
  const tab = page.getByRole("tab", { name: "Collaboration", exact: true });
  await expect(tab, "native Collaboration workspace tab must be registered").toBeVisible();
  await tab.click();

  const view = page.locator("umbfy-collaboration-discussions");
  await expect(view).toBeVisible();
  await expect(view.getByText("No discussions match this filter.")).toBeVisible();
  await capture(page, testInfo, "empty");

  const body = "Please review the article introduction before publishing.";
  const reply = "Review completed. The introduction is ready.";
  await view.locator('uui-button[label="New discussion"]').click();
  const create = page.locator("umbfy-discussion-create-modal");
  await expect(create).toBeVisible();
  await expect(view.locator("uui-textarea")).toHaveCount(0);
  await create.locator('uui-textarea[label="Start a discussion"] textarea').fill(body);
  const start = create.locator('uui-button[label="Post discussion"]');
  await expect(start).toBeEnabled();
  await capture(page, testInfo, "discussion-create-sidebar");
  const discussionResponse = page.waitForResponse(r =>
    r.request().method() === "POST" && r.url().includes("/collaboration/discussions/content/"));
  await start.click();
  expect((await discussionResponse).ok(), "create discussion API response").toBe(true);
  await expect(create).toHaveCount(0);
  await view.locator("button.thread").filter({ hasText: body }).click();
  const details = page.locator("umbfy-discussion-catalog-modal");
  await expect(details.getByText("No replies yet.")).toBeVisible();
  await expect(details.getByText(body, { exact: true })).toBeVisible();

  await details.locator('uui-textarea[label="Message reply"] textarea').fill(reply);
  const replyResponse = page.waitForResponse(r =>
    r.request().method() === "POST" && r.url().includes("/collaboration/discussions/content/") && r.url().endsWith("/replies"));
  await details.locator('uui-button[label="Send message"]').click();
  expect((await replyResponse).ok(), "reply API response").toBe(true);
  await expect(details.getByText(reply, { exact: true })).toBeVisible();
  await capture(page, testInfo, "discussion-and-reply");
  const authored = details.locator("article.entry").filter({ hasText: body });
  await authored.locator('uui-button[label="Edit comment"]').click();
  await expect(authored.locator('uui-textarea[label="Edit comment"] textarea')).toBeVisible();
  await authored.locator('uui-textarea[label="Edit comment"] textarea').fill(body + " Thank you.");
  await capture(page, testInfo, "discussion-edit-sidebar");
  await authored.locator('uui-button[label="Save comment"]').click();
  await expect(details.getByText(body + " Thank you.", { exact: true })).toBeVisible();
  await details.locator('uui-button[label="Close discussion"]').click();
  await expect(details).toHaveCount(0);

  await page.reload();
  await view.locator("button.thread").filter({ hasText: body }).click();
  await expect(details.getByText(reply, { exact: true })).toBeVisible();
  const resolve = page.waitForResponse(r =>
    r.request().method() === "PUT" && r.url().includes("/collaboration/discussions/content/") && r.url().endsWith("/resolution"));
  await details.locator('uui-button[label="Resolve discussion"]').click();
  expect((await resolve).status()).toBe(204);
  await expect(details.getByText("Resolved", { exact: true })).toBeVisible();
  await details.locator('uui-button[label="Close discussion"]').click();
  await expect(view.getByText("No discussions match this filter.")).toBeVisible();
  await view.locator('uui-button[label="Show resolved discussions"]').click();
  await view.locator("button.thread").filter({ hasText: body }).click();
  await expect(details.getByText(reply, { exact: true })).toBeVisible();
  await expect(details.locator('uui-button[label="Reopen discussion"]')).toBeVisible();
  await capture(page, testInfo, "resolved");

});

/** Native buttons fall back to the browser font unless they inherit it, so check all text, shadow roots included. */
async function expectBackofficeFont(host: Locator) {
  const other = await host.evaluate(element => {
    const expected = getComputedStyle(document.body).fontFamily;
    const found: string[] = [];
    const visit = (node: Element) => {
      const text = [...node.childNodes].filter(child => child.nodeType === Node.TEXT_NODE).map(child => child.textContent?.trim()).join("");
      if (text && node.checkVisibility() && getComputedStyle(node).fontFamily !== expected)
        found.push(node.tagName + ": " + text + " → " + getComputedStyle(node).fontFamily);
      // Header app buttons are enlarged for their icon; that must not reach the buttons inside the popup.
      if (node.matches(".collaboration-panel uui-button") && getComputedStyle(node).fontSize !== "14px")
        found.push("Button: " + node.getAttribute("label") + " → " + getComputedStyle(node).fontSize);
      for (const child of [...node.children, ...(node.shadowRoot?.children ?? [])])
        if (!["STYLE", "SCRIPT"].includes(child.tagName)) visit(child);
    };
    visit(element);
    return found;
  });
  expect(other).toEqual([]);
}

async function chooseAssignee(page: Page, name: string, opened?: () => Promise<unknown>, group = "Editors") {
  const picker = page.locator("umbfy-assignee-picker-modal");
  const user = picker.locator(`uui-ref-node-user[name=${JSON.stringify(name)}]`);
  const choose = picker.locator('uui-button[label="Choose assignee"]');
  // The list is there before any search, with each user's groups.
  await expect(user).toContainText(group);
  await expect(choose).toHaveAttribute("disabled", "");
  await picker.locator('uui-input[label="Search users by name"] input').fill("no such user");
  await expect(picker.getByText("No matching users with access to this item.")).toBeVisible();
  await picker.locator('uui-input[label="Search users by name"] input').fill(name);
  await expect(picker.locator("uui-ref-node-user")).toHaveCount(1);
  await user.click();
  await expect(user).toHaveAttribute("selected", "");
  await opened?.();
  await choose.click();
  await expect(picker).toHaveCount(0);
}

test("Collaboration mentions and replies reach the correct inbox", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  await login(page);
  const { email, password } = scenarioEditor(seed, "mentions");

  await openDocument(page, seed.articleKey);
  await page.getByRole("tab", { name: "Collaboration", exact: true }).click();
  const view = page.locator("umbfy-collaboration-discussions");
  const message = "Please validate the updated article.";
  await view.locator('uui-button[label="New discussion"]').click();
  const create = page.locator("umbfy-discussion-create-modal");
  await create.locator('uui-textarea[label="Start a discussion"] textarea').fill(message);
  const picker = create.locator("umbfy-discussion-mention-picker");
  await picker.locator("summary").click();
  await picker.locator('uui-input[label="Search editors by name"] input').fill("CI Collaboration Editor");
  await picker.locator('uui-button[label="Search editors"]').click();
  await picker.locator('uui-button[label="Mention CI Collaboration Editor"]').click();
  await expect(picker.locator('uui-button[label="Remove mention CI Collaboration Editor"]')).toBeVisible();
  await capture(page, testInfo, "mention-picker");
  const posted = page.waitForResponse(r => r.request().method() === "POST" && r.url().includes("/collaboration/discussions/content/"));
  await create.locator('uui-button[label="Post discussion"]').click();
  expect((await posted).ok()).toBe(true);
  await expect(create).toHaveCount(0);

  const editorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const editor = await editorContext.newPage();
    await login(editor, { email, password });
    await editor.goto("/umbraco/section/content/dashboard/collaboration-inbox");
    const inbox = editor.locator("umbfy-collaboration-inbox");
    await expect(inbox.getByText("You were mentioned", { exact: true })).toBeVisible();
    await expect(inbox.getByText(seed.articleName + " · Content")).toBeVisible();
    await capture(editor, testInfo, "recipient-inbox");
    const messageHeader = editor.locator("umbfy-collaboration-header-app");
    await expect(messageHeader).toHaveCount(1);
    await expect(editor.locator("umbfy-discussion-messages-header")).toHaveCount(0);
    await expect(messageHeader.locator("uui-button.header-trigger")).toHaveCount(1);
    await expect(messageHeader.locator("uui-button-group.collaboration-view-switcher uui-button")).toHaveCount(3);
    await expect(messageHeader.locator('uui-button[label="Collaboration (1 unread)"]')).toBeVisible();
    await messageHeader.locator('uui-button[label="Collaboration (1 unread)"]').click();
    await expect(messageHeader.getByText("You were mentioned", { exact: true })).toBeVisible();
    await expect.poll(async () => (await messageHeader.locator("#umbfy-collaboration-team-pulse").boundingBox())?.x ?? 0)
      .toBeGreaterThan(700);
    await capture(editor, testInfo, "message-header");
    await capture(editor, testInfo, "unified-header-messages");
    await expectBackofficeFont(messageHeader);
    const viewSwitcher = messageHeader.locator("uui-button-group.collaboration-view-switcher");
    await expect(viewSwitcher.locator('uui-button[data-view="messages"]')).toHaveAttribute("aria-pressed", "true");
    const activeColors = await viewSwitcher.getByRole("button", { name: /Messages.*selected/ }).evaluate(element => {
      const style = getComputedStyle(element);
      return { fill: style.backgroundColor, text: style.color };
    });
    expect(activeColors.fill).not.toBe("rgba(0, 0, 0, 0)");
    expect(activeColors.fill).not.toBe(activeColors.text);
    await viewSwitcher.locator('uui-button[data-view="team"]').click();
    await expect(viewSwitcher.locator('uui-button[data-view="team"]')).toHaveAttribute("aria-pressed", "true");
    await expect(viewSwitcher.locator('uui-button[data-view="messages"]')).toHaveAttribute("aria-pressed", "false");
    await expect(messageHeader.getByText("Team Pulse", { exact: true })).toBeVisible();
    await expect(messageHeader.getByText("You were mentioned", { exact: true })).not.toBeVisible();
    await expect(messageHeader.getByText("You", { exact: true })).toBeVisible();
    await capture(editor, testInfo, "unified-header-team");
    await expectBackofficeFont(messageHeader);
    await messageHeader.locator('uui-button-group.collaboration-view-switcher uui-button[data-view="messages"]').click();
    await expect(messageHeader.getByText("You were mentioned", { exact: true })).toBeVisible();
    await messageHeader.locator('uui-button[label="Close collaboration"]').click();
    await inbox.locator('uui-button[label="Mark read"]').click();
    await expect(inbox.locator('uui-button[label="Mark unread"]')).toBeVisible();
    await editor.reload();
    await expect(inbox.locator('uui-button[label="Mark unread"]')).toBeVisible();
    await inbox.locator('uui-button[label="Mark unread"]').click();
    await expect(inbox.locator('uui-button[label="Mark read"]')).toBeVisible();

    await inbox.locator('uui-button[label="Open discussion"]').click();
    const editorDetails = editor.locator("umbfy-discussion-catalog-modal");
    await expect(editorDetails.getByText(message + " @CI Collaboration Editor", { exact: true })).toBeVisible();
    await expect(editor).toHaveURL(/dashboard\/collaboration-discussions#inbox$/);
    const replyInput = editorDetails.locator('uui-textarea[label="Message reply"] textarea');
    await replyInput.click();
    await expect(replyInput).toBeFocused();
    await replyInput.fill("The article has been validated.");
    await expect(replyInput).toHaveValue("The article has been validated.");
    const replyButton = editorDetails.locator('uui-button[label="Send message"]');
    await expect(replyButton).toBeEnabled();
    const replyResponse = editor.waitForResponse(r =>
      r.request().method() === "POST" && r.url().includes("/collaboration/discussions/content/") && r.url().endsWith("/replies"));
    await replyButton.click();
    expect((await replyResponse).ok(), "editor reply API response").toBe(true);
    await expect(editorDetails.getByText("The article has been validated.", { exact: true })).toBeVisible();
    await capture(editor, testInfo, "inbox-discussion-sidebar");
    await editorDetails.locator('uui-button[label="Close discussion"]').click();
    await expect(editorDetails).toHaveCount(0);
    await expect(inbox).toBeVisible();

    await page.goto("/umbraco/section/content/dashboard/collaboration-inbox");
    const adminInbox = page.locator("umbfy-collaboration-inbox");
    await expect(adminInbox.getByText("New discussion reply", { exact: true })).toBeVisible();
    const adminHeader = page.locator("umbfy-collaboration-header-app");
    await expect(adminHeader.locator('uui-button[label="Collaboration (1 unread)"]')).toBeVisible();
    await adminHeader.locator('uui-button[label="Collaboration (1 unread)"]').click();
    await adminHeader.locator("button.message-row").filter({ hasText: seed.articleName }).click();
    const chat = page.locator("umbfy-discussion-catalog-modal");
    await expect(page).toHaveURL(/dashboard\/collaboration-discussions#inbox$/);
    await expect(chat.getByText("The article has been validated.", { exact: true })).toBeVisible();
    await capture(page, testInfo, "chat-conversation");
    await expectBackofficeFont(chat);
    const editorHeader = editor.locator("umbfy-collaboration-header-app");
    await editorHeader.locator("uui-button.header-trigger").click();
    await editorHeader.locator('uui-button-group.collaboration-view-switcher uui-button[data-view="team"]').click();
    await expect(editorHeader.getByText("Team Pulse", { exact: true })).toBeVisible();
    await chat.locator('uui-textarea[label="Message reply"] textarea').fill("Thank you for checking the article.");
    await chat.locator('uui-button[label="Send message"]').click();
    await expect(chat.getByText("Thank you for checking the article.", { exact: true })).toBeVisible();
    // The admin reply should notify the editor who participated, even though the admin owns the thread.
    await chat.locator('uui-button[label="Close discussion"]').click();
    await expect(chat).toHaveCount(0);
    await expect(adminHeader.locator("uui-button.header-trigger")).not.toHaveAttribute("label", /unread/);
    await expect(editorHeader.locator('uui-button[label="Collaboration (2 unread)"]')).toBeVisible({ timeout: 45_000 });
    await expect(editor.getByText("New collaboration message", { exact: true })).toBeVisible({ timeout: 10_000 });
    await expect(editorHeader.getByText("Team Pulse", { exact: true })).toBeVisible();
    await capture(editor, testInfo, "incoming-message-peek");
    await editorHeader.locator('uui-button-group.collaboration-view-switcher uui-button[data-view="messages"]').click();
    await expect(editorHeader.getByText("New discussion reply", { exact: true })).toBeVisible();
    await editorHeader.locator('uui-button[label="Close collaboration"]').click();
    await expect(adminInbox.getByText("You were mentioned", { exact: true })).toHaveCount(0);
    await capture(page, testInfo, "reply-inbox");
    await adminInbox.locator('uui-button[label="Dismiss notification"]').click();
    await expect(adminInbox.getByText("You're all caught up.")).toBeVisible();
    await page.reload();
    await expect(adminInbox.getByText("You're all caught up.")).toBeVisible();

    await page.goto("/umbraco/section/content/dashboard/collaboration-discussions");
    const catalog = page.locator("umbfy-collaboration-discussion-catalog");
    await expect(catalog.getByText("Open", { exact: true }).last()).toBeVisible();
    await expect(catalog.locator("button.title").filter({ hasText: message })).toBeVisible();
    await capture(page, testInfo, "discussion-catalog");
    await catalog.locator("button.title").filter({ hasText: message }).click();
    const sidebar = page.locator("umbfy-discussion-catalog-modal");
    await expect(sidebar).toBeVisible();
    await expect(sidebar.getByText("Discussion started", { exact: true })).toBeVisible();
    await expect(sidebar.getByText("Thank you for checking the article.", { exact: true })).toBeVisible();
    await expect(sidebar.locator('uui-button[label="Close discussion"]')).toBeInViewport({ ratio: 1 });
    await capture(page, testInfo, "discussion-activity-sidebar");
    await sidebar.locator('uui-button[label="Close discussion"]').click();
  } finally {
    await editorContext.close();
  }
});

test("Field discussions and assigned content requests preserve the exact property", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  await login(page);
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const { email, password } = scenarioEditor(seed, "fieldRequests");

  await openDocument(page, seed.articleKey);
  const path = "/umbraco/management/api/v1/umbfy/collaboration/discussions/content/" + seed.articleKey;
  const field = page.locator('[data-mark="property:summary"]');
  const actionButton = field.locator('uui-button[data-mark="open-property-actions"]');
  await expect(actionButton).toBeVisible();
  await actionButton.click();
  const action = field.locator('uui-menu-item[label="Field discussions / request change"]');
  await expect(action).toBeVisible();
  await capture(page, testInfo, "field-action");
  await action.click();
  const sidebar = page.locator("umbfy-property-discussion-modal");
  await expect(sidebar.getByText("Summary", { exact: true })).toBeVisible();
  await expect(sidebar.locator("header [data-discussion-scope]")).toHaveText("Shared field");
  await expect(sidebar.getByText("No discussions for this field.")).toBeVisible();

  const note = "Keep the summary concise.";
  await sidebar.locator('uui-textarea[label="Field discussion message"] textarea').fill(note);
  await sidebar.locator('uui-button[label="Create field discussion"]').click();
  await expect(sidebar.getByText(note, { exact: true })).toBeVisible();
  await sidebar.locator('uui-button[label="Back to field discussions"]').click();
  await expect(sidebar.getByText(note, { exact: true })).toBeVisible();
  await capture(page, testInfo, "field-notes");
  await expectBackofficeFont(sidebar);
  await capture(page, testInfo, "discussion-scope-field");
  await sidebar.locator('uui-button[label="Request change"]').click();
  const message = "Update the article summary with the approved introduction.";
  await sidebar.locator('uui-textarea[label="Field discussion message"] textarea').fill(message);
  await sidebar.locator('umbfy-assignee-input uui-button[label="Add assignee"]').click();
  await chooseAssignee(page, "CI Field Editor");
  await expect(sidebar.locator('umbfy-assignee-input uui-ref-node-user[name="CI Field Editor"]')).toBeVisible();
  await expect(sidebar.locator('uui-button[label="Create field discussion"]')).toBeEnabled();
  await capture(page, testInfo, "field-request-form");
  const posted = page.waitForResponse(r => r.request().method() === "POST" && r.url() === new URL(path, page.url()).href);
  await sidebar.locator('uui-button[label="Create field discussion"]').click();
  const response = await posted;
  expect(response.ok()).toBe(true);
  const request = await response.json();
  expect(request.property.target.propertyAlias).toBe("summary");
  expect(request.property.target.culture).toBeNull();
  expect(request.property.requestType).toBe("change-request");
  expect(request.property.target.propertyKey).toMatch(/^[0-9a-f-]{36}$/i);
  await expect(sidebar.getByText(message, { exact: true })).toBeVisible();
  await sidebar.locator('uui-button[label="Close field discussions"]').click();
  const titleList = await page.request.get(path + "?propertyAlias=title", { headers });
  expect(titleList.ok()).toBe(true);
  expect((await titleList.json()).total).toBe(0);
  const summaryList = await page.request.get(path + "?propertyAlias=summary", { headers });
  expect(summaryList.ok()).toBe(true);
  expect((await summaryList.json()).total).toBe(2);
  const updated = await page.request.post(path, { headers, data: { body: "Invalid field",
    property: { alias: "not-a-real-property", requestType: "note" } } });
  expect(updated.status()).toBe(404);

  const editorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const editor = await editorContext.newPage();
    await login(editor, { email, password });
    await editor.goto("/umbraco/section/content");
    const header = editor.locator("umbfy-collaboration-header-app");
    await expect(header.locator('uui-button[label="Collaboration (1 unread)"]')).toBeVisible();
    await header.locator('uui-button[label="Collaboration (1 unread)"]').click();
    await expect(header.getByText("Content change requested · Summary", { exact: true })).toBeVisible();
    await expect(header.locator("button.message-row").filter({ hasText: "Content change requested" }).locator("[data-discussion-scope]")).toHaveText("Shared field");
    await capture(editor, testInfo, "assigned-field-notification");
    await capture(editor, testInfo, "discussion-scope-header");
    await header.locator("button.message-row").filter({ hasText: "Content change requested" }).click();
    const fieldDetails = editor.locator("umbfy-discussion-catalog-modal");
    await expect(fieldDetails.getByText(message, { exact: true })).toBeVisible();
    await expect(fieldDetails.getByText("Summary · Change request", { exact: true })).toBeVisible();
    await expect(fieldDetails.locator("[data-discussion-scope]")).toContainText("Shared field");
    await expect(fieldDetails.locator('uui-button[label="Open property"]')).toBeVisible();
    await fieldDetails.locator('uui-button[label="Close discussion"]').click();
    await expect(fieldDetails).toHaveCount(0);
    await header.locator("uui-button.header-trigger").click();
    // The header polls this list: it must ask for this editor's own tasks, not for every discussion on the site.
    const pending = editor.waitForResponse(r => r.url().includes("/umbfy/collaboration/tasks?scope=all&status=active"));
    await header.locator('uui-button-group.collaboration-view-switcher uui-button[data-view="changes"]').click();
    expect((await pending).ok()).toBe(true);
    await expect(header.locator('uui-button-group.collaboration-view-switcher uui-button[data-view="changes"]')).toHaveAttribute("aria-pressed", "true");
    await expect(header.getByText("Pending tasks and changes", { exact: true })).toBeVisible();
    await expect(header.getByText("Assigned to you", { exact: true })).toBeVisible();
    await expectBackofficeFont(header);
    await expect(header.locator("button.message-row").filter({ hasText: "Assigned to you" }).locator("[data-discussion-scope]")).toHaveText("Shared field");
    await capture(editor, testInfo, "pending-field-requests");
    await capture(editor, testInfo, "unified-header-changes");
    await header.locator("button.message-row").filter({ hasText: "Assigned to you" }).click();
    await expect(fieldDetails).toBeVisible();
    await fieldDetails.locator('uui-button[label="Mark in progress"]').click();
    await expect(fieldDetails.getByText("In progress", { exact: true })).toBeVisible();
    await fieldDetails.locator('uui-button[label="Submit for review"]').click();
    await expect(fieldDetails.getByText("Awaiting review", { exact: true })).toBeVisible();
    await expect(fieldDetails.getByText("Update submitted for review.", { exact: true })).toBeVisible();
    await expect(fieldDetails.getByText("Status change", { exact: true })).toHaveCount(2);
    await capture(editor, testInfo, "field-awaiting-review");
    const link = await fieldDetails.locator('uui-button[label="Open property"]').getAttribute("href");
    expect(link).toContain("collaborationField=summary");
    expect(link).toContain("/invariant/view/content");
    expect(link).toContain("culture=");
    await fieldDetails.locator('uui-button[label="Open property"]').click();
    await expect(fieldDetails).toHaveCount(0);
    await expect(editor.locator('[data-mark="property:summary"]')).toBeVisible();

    await page.goto("/umbraco/section/content/dashboard/collaboration-discussions");
    const catalog = page.locator("umbfy-collaboration-discussion-catalog");
    const row = catalog.locator("uui-table-row").filter({ hasText: message });
    await expect(row.getByText("Awaiting review", { exact: true })).toBeVisible();
    await expect(row.locator("[data-discussion-scope]")).toHaveText("Shared field");
    await row.locator('uui-button[label="View discussion activity"]').click();
    const details = page.locator("umbfy-discussion-catalog-modal");
    await expect(details.getByText("Update submitted for review.", { exact: true })).toBeVisible();
    await details.locator('uui-button[label="Resolve"]').click();
    await expect(details.getByText("Resolved", { exact: true })).toBeVisible();
    await expect(details.getByText("Request resolved.", { exact: true })).toBeVisible();
    await expect(details.getByText("Status change", { exact: true })).toHaveCount(3);
    await capture(page, testInfo, "field-resolved-activity");
    await details.locator('uui-button[label="Close discussion"]').click();
    await page.reload();
    await expect(catalog.locator("uui-table-row").filter({ hasText: message }).getByText("Resolved", { exact: true })).toBeVisible();
  } finally {
    await editorContext.close();
  }
});

test("Editorial tasks reuse discussions and support assignment, list and board views", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  await login(page);
  const { email, password } = scenarioEditor(seed, "tasks");
  const title = "Update homepage introduction";
  await openDocument(page, seed.articleKey);
  await page.getByRole("tab", { name: "Collaboration", exact: true }).click();
  const view = page.locator("umbfy-collaboration-discussions");
  const newTask = view.locator('uui-button[label="New editorial task"]');
  await expect(newTask).not.toHaveAttribute("disabled", "");
  await newTask.getByRole("button").click();
  const form = page.locator("umbfy-editorial-task-form");
  await expect(form).toBeVisible();
  await expect(view.locator("umbfy-editorial-task-form")).toHaveCount(0);
  await expect(form.getByText(seed.articleName, { exact: true })).toBeVisible();
  await expect(form.locator('uui-button[label="Create task"]')).toHaveAttribute("disabled", "");
  await form.locator('uui-input[label="Task title"] input').fill(title);
  await form.locator('uui-textarea[label="Task description"] textarea').fill("Check the current introduction and update the description.");
  await form.locator('uui-button[label="High priority"]').click();
  await form.getByLabel("Task due date").fill("2025-01-01");
  await form.locator('umbfy-assignee-input uui-button[label="Add assignee"]').click();
  await chooseAssignee(page, "CI Task Editor", () => capture(page, testInfo, "assignee-picker"));
  await expect(form.locator('umbfy-assignee-input uui-ref-node-user[name="CI Task Editor"]')).toContainText("Editors");
  await capture(page, testInfo, "task-create-sidebar");
  const posted = page.waitForResponse(r => r.request().method() === "POST" && r.url().endsWith("/tasks"));
  await form.locator('uui-button[label="Create task"]').click();
  const response = await posted;
  expect(response.ok()).toBe(true);
  const task = await response.json();
  expect(task.task.title).toBe(title);
  expect(task.task.dueDate).toBe("2025-01-01");
  expect(task.property).toBeNull();
  await expect(form).toHaveCount(0);
  const editorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const editor = await editorContext.newPage();
    await login(editor, { email, password });
    await editor.goto("/umbraco/section/content/dashboard/collaboration-discussions#inbox");
    const taskInbox = editor.locator("umbfy-collaboration-inbox");
    const taskNotification = taskInbox.locator("article.notification").filter({ hasText: title }).first();
    await taskNotification.locator('uui-button[label="Open task"]').click();
    const taskDetails = editor.locator("umbfy-discussion-catalog-modal");
    await expect(taskDetails.getByText(title, { exact: true })).toBeVisible();
    await expect(editor).toHaveURL(/dashboard\/collaboration-discussions#inbox$/);
    await capture(editor, testInfo, "inbox-task-sidebar");
    await taskDetails.locator('uui-button[label="Close discussion"]').click();
    await expect(taskDetails).toHaveCount(0);
    await editor.goto("/umbraco/section/content/dashboard/collaboration-discussions#overview");
    const overview = editor.locator("umbfy-collaboration-overview");
    await expect(overview.locator('[data-queue="assigned"] button.item').filter({ hasText: title })).toBeVisible();
    // An overdue task may also have a reminder in the inbox. Match the assignment event, not only its task title.
    const assignment = overview.locator('[data-queue="inbox"] button.item')
      .filter({ hasText: title }).filter({ hasText: "Content change requested" });
    await expect(assignment).toBeVisible();
    await expect(overview.locator("[aria-busy=true]")).toHaveCount(0);
    await expect(overview.getByRole("alert")).toHaveCount(0);
    await capture(editor, testInfo, "team-workspace-assignee");
    await overview.locator('[data-queue="assigned"] button.item').filter({ hasText: title }).click();
    await expect(taskDetails.getByText(title, { exact: true })).toBeVisible();
    await capture(editor, testInfo, "team-workspace-task-sidebar");
    await taskDetails.locator('uui-button[label="Close discussion"]').click();
    await expect(taskDetails).toHaveCount(0);
    await overview.locator('uui-button[label="View my tasks"]').click();
    await expect(editor.locator("umbfy-editorial-task-board").getByText(title, { exact: true })).toBeVisible();
    await editor.goto("/umbraco/section/content/dashboard/collaboration-discussions");
    const catalog = editor.locator("umbfy-collaboration-discussion-catalog");
    await catalog.locator('uui-tab[label="Tasks"]').click();
    const board = catalog.locator("umbfy-editorial-task-board");
    await expect(board.getByText(title, { exact: true })).toBeVisible();
    await expect(board.getByText("Overdue", { exact: true })).toBeVisible();
    await expect(board.locator("uui-table-row").filter({ hasText: title }).locator("[data-discussion-scope]")).toHaveText("Entire item");
    await capture(editor, testInfo, "task-list");
    await capture(editor, testInfo, "discussion-scope-tasks");
    await board.locator('uui-button[label="Board view"]').click();
    await expect(board.locator(".task-card").filter({ hasText: title })).toBeVisible();
    await expect(board.locator(".task-card").filter({ hasText: title }).locator("[data-discussion-scope]")).toHaveText("Entire item");
    await capture(editor, testInfo, "task-board");
    await board.locator(".task-card").filter({ hasText: title }).click();
    const details = editor.locator("umbfy-discussion-catalog-modal");
    await expect(details.getByText(title, { exact: true })).toBeVisible();
    await details.locator('uui-button[label="Mark in progress"]').click();
    await expect(details.getByText("In progress", { exact: true })).toBeVisible();
    await details.locator('uui-button[label="Submit for review"]').click();
    await expect(details.getByText("Awaiting review", { exact: true })).toBeVisible();
    await expect(details.getByText("Update submitted for review.", { exact: true })).toBeVisible();
    await capture(editor, testInfo, "task-activity");
    await details.locator('uui-button[label="Close discussion"]').click();
    await page.goto("/umbraco/section/content/dashboard/collaboration-discussions#overview");
    const ownCatalog = page.locator("umbfy-collaboration-discussion-catalog");
    const ownOverview = ownCatalog.locator("umbfy-collaboration-overview");
    await expect(ownOverview.locator('[data-queue="reviews"] button.item').filter({ hasText: title })).toBeVisible();
    await expect(ownOverview.locator("[aria-busy=true]")).toHaveCount(0);
    await expect(ownOverview.getByRole("alert")).toHaveCount(0);
    await capture(page, testInfo, "team-workspace-review");
    const reviewPage = page.waitForResponse(r => r.url().includes("/collaboration/tasks?") &&
      new URL(r.url()).searchParams.get("scope") === "created" &&
      new URL(r.url()).searchParams.get("status") === "awaiting-review");
    await ownOverview.locator('uui-button[label="View tasks in review"]').click();
    expect((await reviewPage).ok()).toBe(true);
    await expect(ownCatalog.locator('uui-button[label="Assigned by me"]')).toHaveAttribute("aria-pressed", "true");
    await expect(ownCatalog.getByLabel("Task status filter")).toHaveValue("awaiting-review");
    await expect(ownCatalog.locator("umbfy-editorial-task-board uui-loader-bar")).toHaveCount(0);
    await capture(page, testInfo, "team-workspace-review-filter");
    await ownCatalog.locator("button.title").filter({ hasText: title }).click();
    const ownDetails = page.locator("umbfy-discussion-catalog-modal");
    await ownDetails.locator('uui-button[label="Edit task details"]').click();
    const edit = page.locator("umbfy-editorial-task-form");
    await expect(edit).toBeVisible();
    await edit.locator('umbfy-assignee-input uui-button[label="Change assignee"]').click();
    const editPicker = page.locator("umbfy-assignee-picker-modal");
    await expect(editPicker.locator('uui-ref-node-user[name="CI Task Editor"]')).toBeVisible();
    await editPicker.locator('uui-button[label="Close user picker"]').click();
    await expect(editPicker).toHaveCount(0);
    // Changing details leaves the request state intact; reassigning resets it.
    await edit.locator('uui-button[label="Normal priority"]').click();
    await capture(page, testInfo, "task-edit-sidebar");
    await edit.locator('uui-button[label="Save task details"]').click();
    await expect(ownDetails.getByText("Task details updated.", { exact: true })).toBeVisible();
    await ownDetails.locator('uui-button[label="Resolve"]').click();
    await expect(ownDetails.getByText("Resolved", { exact: true })).toBeVisible();
    await expect(ownDetails.getByText("Request resolved.", { exact: true })).toBeVisible();
    await ownDetails.locator('uui-button[label="Close discussion"]').click();

    // Global task creation uses the same sidebar; the native picker selects a saved item.
    const ownBoard = ownCatalog.locator("umbfy-editorial-task-board");
    await ownBoard.locator('uui-button[label="New editorial task"]').click();
    const globalForm = page.locator("umbfy-editorial-task-form");
    await expect(globalForm.locator('uui-button[label="Create task"]')).toHaveAttribute("disabled", "");
    await globalForm.locator('uui-button[label="Select content"]').click();
    const tree = page.locator("umb-document-picker-modal, umb-tree-picker-modal");
    await expect(tree).toBeVisible();
    // Newer Umbraco versions expose a separate Search tab; older versions show the field directly.
    const searchTab = tree.getByRole("tab", { name: "Search", exact: true });
    const searchInput = tree.locator("umb-picker-search-field uui-input input");
    await expect(searchTab.or(tree.locator("umb-picker-search-field uui-input input:visible")).first()).toBeVisible();
    if (await searchTab.isVisible()) await searchTab.click();
    await searchInput.fill(seed.homeName, { timeout: 15000 });
    await tree.locator(`umb-picker-search-result uui-ref-node[name=${JSON.stringify(seed.homeName)}]`).click({ timeout: 15000 });
    await tree.getByRole("button", { name: "Select", exact: true }).click();
    await expect(tree).toHaveCount(0);
    await expect(globalForm.getByText(seed.homeName, { exact: true })).toBeVisible();
    await globalForm.locator('uui-input[label="Task title"] input').fill("Check homepage content");
    await globalForm.locator('uui-textarea[label="Task description"] textarea').fill("Review the homepage information.");
    await globalForm.locator('umbfy-assignee-input uui-button[label="Add assignee"]').click();
    await chooseAssignee(page, "CI Task Editor");
    await capture(page, testInfo, "dashboard-task-sidebar");
    const globalPost = page.waitForResponse(r => r.request().method() === "POST" && r.url().endsWith("/tasks"));
    await globalForm.locator('uui-button[label="Create task"]').click();
    expect((await globalPost).ok()).toBe(true);
    await expect(globalForm).toHaveCount(0);
    await expect(ownBoard.getByText("Check homepage content", { exact: true })).toBeVisible();
    await capture(page, testInfo, "collaboration-tasks-dashboard");
  } finally {
    await editorContext.close();
  }
});

test("Collaboration dashboard navigates Overview, Inbox, Discussions and Tasks in both sections", async ({ page }, testInfo) => {
  await login(page);
  const catalog = page.locator("umbfy-collaboration-discussion-catalog");
  const group = catalog.locator("uui-tab-group.view-switch");
  for (const section of ["content", "media"]) {
    const dashboard = "/umbraco/section/" + section + "/dashboard/collaboration-discussions";
    // Previous inbox bookmarks must redirect to the same dashboard without a duplicate tab.
    await page.goto("/umbraco/section/" + section + "/dashboard/collaboration-inbox");
    await expect(page).toHaveURL(new RegExp(dashboard + "#inbox$"));
    await expect(page.getByRole("tab", { name: "Collaboration", exact: true })).toHaveCount(1);
    await expect(page.getByRole("tab", { name: "Collaboration inbox", exact: true })).toHaveCount(0);
    await expect(group.locator("uui-tab")).toHaveCount(5);
    await expect(group.locator('uui-tab[label="Inbox"]')).toHaveAttribute("active", "");
    await expect(catalog.locator("umbfy-collaboration-inbox")).toBeVisible();
    await expect(catalog.getByRole("tabpanel", { name: "Inbox" })).toBeVisible();
    await expect(catalog.locator("umbfy-editorial-task-board")).toHaveCount(0);
    await expect(catalog.locator('uui-button[label="Refresh inbox"]')).toBeVisible();
    await expect(catalog.locator("umbfy-collaboration-inbox uui-loader")).toHaveCount(0);
    if (section === "content") await capture(page, testInfo, "dashboard-navigation-inbox");

    await group.getByRole("tab", { name: "Overview", exact: true }).press("Enter");
    await expect(catalog.getByRole("tabpanel", { name: "Overview" })).toBeVisible();
    const overview = catalog.locator("umbfy-collaboration-overview");
    await expect(overview.locator("section.panel")).toHaveCount(4);
    await expect(overview.locator("[aria-busy=true]")).toHaveCount(0);
    await expect(overview.getByRole("alert")).toHaveCount(0);
    await expect(page).toHaveURL(new RegExp(dashboard + "#overview$"));
    await page.reload();
    await expect(overview.locator("section.panel")).toHaveCount(4);
    await expect(overview.locator("[aria-busy=true]")).toHaveCount(0);
    if (section === "media") await capture(page, testInfo, "team-workspace-media");
    else {
      const reviewRequest = "**/umbfy/collaboration/tasks?scope=created&status=awaiting-review&take=3";
      await page.route(reviewRequest, route => route.abort());
      await overview.locator('uui-button[label="Refresh overview"]').click();
      await expect(overview.locator('[data-queue="reviews"] [role="alert"]')).toBeVisible();
      await expect(overview.locator("[aria-busy=true]")).toHaveCount(0);
      await expect(overview.getByRole("alert")).toHaveCount(1);
      await page.unroute(reviewRequest);
      await overview.locator('uui-button[label="Refresh overview"]').click();
      await expect(overview.locator("[aria-busy=true]")).toHaveCount(0);
      await expect(overview.getByRole("alert")).toHaveCount(0);
    }

    await group.getByRole("tab", { name: "Discussions", exact: true }).press("Enter");
    await expect(group.locator('uui-tab[label="Discussions"]')).toHaveAttribute("active", "");
    await expect(catalog.getByRole("tabpanel", { name: "Discussions" })).toBeVisible();
    await expect(catalog.locator('uui-button[label="Refresh discussion list"]')).toBeVisible();
    await expect(catalog.locator("umbfy-collaboration-inbox")).toHaveCount(0);
    await expect(page).toHaveURL(new RegExp(dashboard + "#discussions$"));
    await expect(catalog.locator("uui-loader-bar")).toHaveCount(0);
    if (section === "content") await capture(page, testInfo, "dashboard-navigation-discussions");

    await group.getByRole("tab", { name: "Tasks", exact: true }).click();
    await expect(catalog.locator("umbfy-editorial-task-board")).toBeVisible();
    await expect(group.locator('uui-tab[label="Tasks"]')).toHaveAttribute("active", "");
    await expect(catalog.getByRole("tabpanel", { name: "Tasks" })).toBeVisible();
    await expect(page).toHaveURL(new RegExp(dashboard + "#tasks$"));
    await page.reload();
    await expect(catalog.locator("umbfy-editorial-task-board")).toBeVisible();
    await expect(group.locator('uui-tab[label="Tasks"]')).toHaveAttribute("active", "");
    await expect(catalog.locator('uui-button[label="New editorial task"]')).toBeVisible();
    const board = catalog.locator("umbfy-editorial-task-board");
    await board.getByRole("button", { name: "Assigned by me", exact: true }).click();
    await expect(board.locator('uui-button[label="Assigned by me"]')).toHaveAttribute("aria-pressed", "true");
    await expect(board.locator("uui-loader-bar")).toHaveCount(0);
    if (section === "content") await capture(page, testInfo, "dashboard-navigation-tasks");
    else await capture(page, testInfo, "dashboard-navigation-media");

    const header = page.locator("umbfy-collaboration-header-app");
    await header.locator("uui-button.header-trigger").click();
    await header.locator('uui-button[data-view="changes"]').click();
    await expect(header.locator('uui-button[label="Open task dashboard"]')).toHaveAttribute("href", dashboard + "#tasks");
    await expect(header.locator('uui-button[label="Open collaboration dashboard"]')).toHaveAttribute("href", dashboard + "#discussions");
    await header.locator('uui-button[data-view="messages"]').click();
    const inboxLink = header.locator('uui-button[label="Open full collaboration inbox"]');
    await expect(inboxLink).toHaveAttribute("href", dashboard + "#inbox");
    await inboxLink.click();
    await expect(catalog.locator("umbfy-collaboration-inbox")).toBeVisible();
    await expect(page).toHaveURL(new RegExp(dashboard + "#inbox$"));
  }
});

test("Editorial task reminders reach the assignee once per deadline and stage", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  await login(page);
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const { email, password, key: assigneeKey } = scenarioEditor(seed, "reminders");

  const editorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const editor = await editorContext.newPage();
    await login(editor, { email, password });
    await editor.goto("/umbraco/section/content/dashboard/collaboration-discussions#inbox");
    const inbox = editor.locator("umbfy-collaboration-inbox");
    await expect(inbox.getByText("You're all caught up.")).toBeVisible();
    const editorHeaders = { Authorization: "Bearer " + readRememberedBearer(editor) };
    const endpoint = "/umbraco/management/api/v1/umbfy/collaboration/discussions/content/" + seed.articleKey;
    const inboxEndpoint = "/umbraco/management/api/v1/umbfy/collaboration/inbox";
    const date = (offset: number) => {
      const value = new Date();
      value.setUTCDate(value.getUTCDate() + offset);
      return value.toISOString().slice(0, 10);
    };
    async function task(title: string, dueDate: string) {
      const response = await page.request.post(endpoint + "/tasks", {
        headers, data: { title, body: "Review the current article.", priority: "normal", dueDate, assigneeKey },
      });
      expect(response.ok()).toBe(true);
      return await response.json() as { threadKey: string; version: number };
    }
    const upcoming = await task("Review article heading", date(1));
    const late = await task("Check overdue introduction", date(-1));
    const future = await task("Plan future content update", date(15));
    type Notification = { key: string; threadKey: string; eventType: string; read: boolean };
    async function reminders() {
      const response = await editor.request.get(inboxEndpoint, { headers: editorHeaders });
      expect(response.ok()).toBe(true);
      const items = (await response.json()).items as Notification[];
      return items.filter(item => ["task-due", "task-overdue"].includes(item.eventType));
    }
    await expect.poll(async () => (await reminders()).map(item => item.eventType).sort(), { timeout: 90_000 })
      .toEqual(["task-due", "task-overdue"]);
    const initial = await reminders();
    expect(initial.find(item => item.eventType === "task-due")?.threadKey).toBe(upcoming.threadKey);
    expect(initial.find(item => item.eventType === "task-overdue")?.threadKey).toBe(late.threadKey);
    expect(initial.some(item => item.threadKey === future.threadKey)).toBe(false);
    const creatorInbox = await page.request.get(inboxEndpoint, { headers });
    expect(creatorInbox.ok()).toBe(true);
    expect(((await creatorInbox.json()).items as Notification[]).some(item =>
      initial.some(reminder => reminder.key === item.key))).toBe(false);

    await inbox.locator('uui-button[label="Refresh inbox"]').click();
    const upcomingRow = inbox.locator("article.notification").filter({ hasText: "Task due soon" });
    const overdueRow = inbox.locator("article.notification").filter({ hasText: "Task overdue" });
    await expect(upcomingRow.getByText("Review article heading", { exact: true })).toBeVisible();
    await expect(overdueRow.getByText("Check overdue introduction", { exact: true })).toBeVisible();
    await expect(upcomingRow).toHaveAttribute("data-task-deadline", "soon");
    await expect(overdueRow).toHaveAttribute("data-task-deadline", "overdue");
    await expect(upcomingRow.getByText("Due tomorrow", { exact: true })).toBeVisible();
    // Wait for the recipient-only live reminder peek, then let notifications close before capturing the dashboard.
    const reminderPeek = editor.getByText("Open Collaboration in the header to review your assigned tasks.", { exact: true });
    await expect(reminderPeek.first()).toBeVisible({ timeout: 45_000 });
    await capture(editor, testInfo, "task-reminders-peek");
    await expect(reminderPeek).toHaveCount(0, { timeout: 20_000 });
    await expect(editor.getByText("New collaboration message", { exact: true })).toHaveCount(0, { timeout: 20_000 });
    await capture(editor, testInfo, "task-reminders-inbox");

    const header = editor.locator("umbfy-collaboration-header-app");
    await header.locator("uui-button.header-trigger").click();
    await expect(header.locator("button.message-row").filter({ hasText: "Task overdue" })).toBeVisible();
    await expect(header.locator("button.message-row").filter({ hasText: "Task due soon" })).toHaveAttribute("data-task-deadline", "soon");
    await expect(header.locator("button.message-row").filter({ hasText: "Task overdue" })).toHaveAttribute("data-task-deadline", "overdue");
    await capture(editor, testInfo, "task-reminders-header");
    await header.locator('uui-button[label="Close collaboration"]').click();

    // Read/dismiss must not re-queue an event. Changing a due date hides old reminders;
    // a new due date has a new key. The reminder itself must not increment the task version.
    await upcomingRow.locator('uui-button[label="Mark read"]').click();
    await expect(upcomingRow.locator('uui-button[label="Mark unread"]')).toBeVisible();
    await overdueRow.locator('uui-button[label="Dismiss notification"]').click();
    await expect(overdueRow).toHaveCount(0);
    const oldUpcoming = initial.find(item => item.threadKey === upcoming.threadKey)!;
    const rescheduled = await page.request.put(endpoint + "/" + upcoming.threadKey + "/task", {
      headers, data: { title: "Review article heading", priority: "normal", dueDate: date(15), assigneeKey, version: upcoming.version },
    });
    expect(rescheduled.status()).toBe(204);
    const futureDue = await page.request.put(endpoint + "/" + future.threadKey + "/task", {
      headers, data: { title: "Plan future content update", priority: "normal", dueDate: date(0), assigneeKey, version: future.version },
    });
    expect(futureDue.status()).toBe(204);
    await expect.poll(async () => (await reminders()).map(item => item.threadKey), { timeout: 90_000 }).toEqual([future.threadKey]);
    expect((await editor.request.put(inboxEndpoint + "/" + oldUpcoming.key, {
      headers: editorHeaders, data: { action: "read" },
    })).status()).toBe(404);

    // A new sweep has processed the future task; the dismissed overdue event did not duplicate.
    const next = (await reminders())[0];
    expect(next.eventType).toBe("task-due");
    const resolved = await page.request.put(endpoint + "/" + future.threadKey + "/request-status", {
      headers, data: { version: future.version + 1, status: "resolved" },
    });
    expect(resolved.status()).toBe(204);
    expect(await reminders()).toEqual([]);
  } finally {
    await editorContext.close();
  }
});

test("Task deadlines highlight overdue, due today and upcoming work", async ({ page }, testInfo) => {
  const seed = await readSeed();
  await login(page);
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const { key: assigneeKey } = scenarioEditor(seed, "deadlines");

  // The UI compares the editor's calendar, not UTC timestamps or elapsed hours.
  const dates = await page.evaluate(() => [-2, 0, 1, 3, 7].map(offset => {
    const value = new Date();
    value.setDate(value.getDate() + offset);
    return [value.getFullYear(), String(value.getMonth() + 1).padStart(2, "0"),
      String(value.getDate()).padStart(2, "0")].join("-");
  }));
  const endpoint = "/umbraco/management/api/v1/umbfy/collaboration/discussions/content/" + seed.articleKey;
  const tasks = [
    { title: "Deadline review: introduction", date: dates[0], kind: "overdue", label: "Overdue" },
    { title: "Deadline review: homepage heading", date: dates[1], kind: "today", label: "Due today" },
    { title: "Deadline review: images", date: dates[2], kind: "soon", label: "Due tomorrow" },
    { title: "Deadline review: page metadata", date: dates[3], kind: "soon", label: "Due in 3 days" },
    { title: "Deadline review: future updates", date: dates[4] },
    { title: "Deadline review: ideas", date: null },
    { title: "Deadline review: completed", date: dates[0] },
  ];
  // Create urgent tasks last so the existing recently-updated ordering makes all urgency levels visible in the evidence.
  for (const task of [...tasks].reverse()) {
    const response = await page.request.post(endpoint + "/tasks", {
      headers, data: { title: task.title, body: "Review the current article.", priority: "normal", dueDate: task.date, assigneeKey },
    });
    expect(response.ok()).toBe(true);
    if (task.title.endsWith("completed")) {
      const thread = await response.json();
      expect((await page.request.put(endpoint + "/" + thread.threadKey + "/request-status", {
        headers, data: { status: "resolved", version: thread.version },
      })).status()).toBe(204);
    }
  }
  await page.goto("/umbraco/section/content/dashboard/collaboration-discussions#tasks");
  const board = page.locator("umbfy-editorial-task-board");
  await board.locator('uui-button[label="Assigned by me"]').click();
  await board.locator('uui-input[label="Search tasks"] input').fill("Deadline review:");
  await board.locator('uui-button[label="Search task list"]').click();
  const row = (title: string) => board.locator("uui-table-row").filter({ hasText: title });
  for (const task of tasks.slice(0, 6)) {
    await expect(row(task.title)).toBeVisible();
    if (task.kind) {
      await expect(row(task.title)).toHaveAttribute("data-task-deadline", task.kind);
      await expect(row(task.title).getByText(task.label!, { exact: true })).toBeVisible();
    } else {
      await expect(row(task.title)).not.toHaveAttribute("data-task-deadline", /.+/);
    }
  }
  const overdue = row(tasks[0].title);
  const normal = row(tasks[4].title);
  expect(await overdue.evaluate(el => getComputedStyle(el).backgroundColor)).not.toBe(
    await normal.evaluate(el => getComputedStyle(el).backgroundColor));
  await capture(page, testInfo, "task-deadline-list");

  await row(tasks[1].title).locator("button.title").click();
  const sidebar = page.locator("umbfy-discussion-catalog-modal");
  await expect(sidebar.locator('[data-task-deadline="today"]').getByText("Due today", { exact: true })).toBeVisible();
  await capture(page, testInfo, "task-deadline-sidebar");
  await sidebar.locator('uui-button[label="Close discussion"]').click();

  await board.locator('uui-button[label="Board view"]').click();
  for (const task of tasks.slice(0, 6)) {
    const card = board.locator("button.task-card").filter({ hasText: task.title });
    await expect(card).toBeVisible();
    if (task.kind) {
      await expect(card).toHaveAttribute("data-task-deadline", task.kind);
      await expect(card.getByText(task.label!, { exact: true })).toBeVisible();
    } else {
      await expect(card).not.toHaveAttribute("data-task-deadline", /.+/);
    }
  }
  await capture(page, testInfo, "task-deadline-board");
  await board.locator('uui-button[label="List view"]').click();
  await board.getByLabel("Task status filter").selectOption("all");
  await expect(row(tasks[6].title)).toBeVisible();
  await expect(row(tasks[6].title)).not.toHaveAttribute("data-task-deadline", /.+/);
  await expect(row(tasks[6].title).getByText("Completed", { exact: true })).toBeVisible();

  const header = page.locator("umbfy-collaboration-header-app");
  await header.locator("uui-button.header-trigger").click();
  await header.locator('uui-button[data-view="changes"]').click();
  const todayRow = header.locator("button.message-row").filter({ hasText: tasks[1].title });
  await expect(todayRow).toHaveAttribute("data-task-deadline", "today");
  await expect(todayRow.getByText("Due today", { exact: true })).toBeVisible();
  await capture(page, testInfo, "task-deadline-header-changes");
  await todayRow.click();
  await expect(sidebar.getByText(tasks[1].title, { exact: true })).toBeVisible();
  await expect(sidebar.locator('[data-task-deadline="today"]').getByText("Due today", { exact: true })).toBeVisible();
  await capture(page, testInfo, "header-task-sidebar");
  await sidebar.locator('uui-button[label="Close discussion"]').click();
  await expect(sidebar).toHaveCount(0);

  await openDocument(page, seed.articleKey);
  await page.getByRole("tab", { name: "Collaboration", exact: true }).click();
  const workspace = page.locator("umbfy-collaboration-discussions");
  const thread = workspace.locator("button.thread").filter({ hasText: tasks[0].title });
  await expect(thread).toHaveAttribute("data-task-deadline", "overdue");
  await thread.click();
  await expect(sidebar.locator('.task-due-detail[data-task-deadline="overdue"]').getByText("Overdue", { exact: true })).toBeVisible();
  await capture(page, testInfo, "task-deadline-workspace");
});

test("Multilingual Collaboration keeps whole-page discussions and editorial tasks in the selected saved variant", async ({ page, browser }, testInfo) => {
  test.setTimeout(240_000);
  const seed = await readSeed();
  const fixture = seed.collaborationVariant;
  if (!fixture) throw new Error("Missing disposable multilingual Collaboration fixture.");
  const { key, englishCulture, arabicCulture } = fixture;
  const enEditor = scenarioEditor(seed, "english");
  const arEditor = scenarioEditor(seed, "arabic");
  await login(page);
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const endpoint = "/umbraco/management/api/v1/umbfy/collaboration/discussions/content/" + key;
  const languages = await page.request.get(endpoint + "/languages", { headers });
  expect(languages.ok()).toBe(true);
  const available = await languages.json();
  expect(available.isVariant).toBe(true);
  expect([...available.cultures].sort()).toEqual([englishCulture, arabicCulture].sort());

  await page.goto("/umbraco/section/content/workspace/document/edit/" + key + "/" + englishCulture + "/view/collaboration-discussions");
  const view = page.locator("umbfy-collaboration-discussions");
  const selector = view.locator('select[aria-label="Discussion language"]');
  await expect(selector).toHaveValue(englishCulture);
  type Thread = { threadKey: string; resourceCulture: string; version: number };
  async function start(body: string, culture: string): Promise<Thread> {
    await view.locator('uui-button[label="New discussion"]').click();
    const create = page.locator("umbfy-discussion-create-modal");
    await expect(create.locator('select[aria-label="New discussion language"]')).toHaveValue(culture);
    await create.locator('uui-textarea[label="Start a discussion"] textarea').fill(body);
    const posted = page.waitForResponse(r => r.request().method() === "POST" && r.url().endsWith(endpoint));
    await create.locator('uui-button[label="Post discussion"]').click();
    await expect(create).toHaveCount(0);
    const response = await posted;
    expect(response.ok()).toBe(true);
    const thread = await response.json() as Thread;
    expect(thread.resourceCulture).toBe(culture);
    await expect(view.locator("button.thread").filter({ hasText: body })).toBeVisible();
    return thread;
  }
  const en = await start("Discuss the English introduction", englishCulture);
  await selector.selectOption(arabicCulture);
  await expect(view.locator("button.thread").filter({ hasText: "Discuss the English introduction" })).toHaveCount(0);
  const ar = await start("Discuss the Arabic introduction", arabicCulture);
  await expect(view.locator("button.thread").filter({ hasText: "Discuss the Arabic introduction" }).locator("[data-discussion-scope]"))
    .toHaveText("Language: " + arabicCulture);
  await capture(page, testInfo, "language-workspace");

  await view.locator('uui-button[label="New editorial task"]').click();
  const form = page.locator("umbfy-editorial-task-form");
  const taskLanguage = form.locator('select[aria-label="Task language"]');
  await expect(taskLanguage).toHaveValue(arabicCulture);
  await form.locator('uui-input[label="Task title"] input').fill("Review Arabic introduction");
  await form.locator('uui-textarea[label="Task description"] textarea').fill("Check the translated introduction.");
  await form.locator('umbfy-assignee-input uui-button[label="Add assignee"]').click();
  // Only editors who can read the chosen language are offered.
  await expect(page.locator('umbfy-assignee-picker-modal uui-ref-node-user[name="CI Arabic Editor"]')).toBeVisible();
  await expect(page.locator('umbfy-assignee-picker-modal uui-ref-node-user[name="CI English Editor"]')).toHaveCount(0);
  await chooseAssignee(page, "CI Arabic Editor", undefined, "CI Arabic collaboration");
  await capture(page, testInfo, "language-task-sidebar");
  const taskPosted = page.waitForResponse(r => r.request().method() === "POST" && r.url().endsWith(endpoint + "/tasks"));
  await form.locator('uui-button[label="Create task"]').click();
  const taskResponse = await taskPosted;
  expect(taskResponse.ok()).toBe(true);
  const task = await taskResponse.json() as Thread;
  expect(task.resourceCulture).toBe(arabicCulture);
  await expect(form).toHaveCount(0);
  await expect(view.locator("button.thread").filter({ hasText: "Review Arabic introduction" })).toBeVisible();

  // A variant cannot be omitted, and a translator cannot be assigned to a different language.
  expect((await page.request.post(endpoint, { headers, data: { body: "Missing scope" } })).status()).toBe(400);
  expect((await page.request.post(endpoint + "/tasks", { headers, data: {
    title: "Invalid assignment", body: "Wrong language", priority: "normal", assigneeKey: enEditor.key, resourceCulture: arabicCulture,
  } })).status()).toBe(400);
  for (const [editor, allowed, own, forbidden] of [
    [enEditor, englishCulture, en, ar], [arEditor, arabicCulture, ar, en],
  ] as const) {
    const context = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
    try {
      const translator = await context.newPage();
      await login(translator, { email: editor.email, password: editor.password });
      const editorHeaders = { Authorization: "Bearer " + readRememberedBearer(translator) };
      const response = await translator.request.get(endpoint + "/languages", { headers: editorHeaders });
      expect(response.ok()).toBe(true);
      expect((await response.json()).cultures).toEqual([allowed]);
      expect((await translator.request.get(endpoint + "/" + own.threadKey, { headers: editorHeaders })).ok()).toBe(true);
      expect((await translator.request.get(endpoint + "/" + forbidden.threadKey, { headers: editorHeaders })).status()).toBe(404);
      expect((await translator.request.post(endpoint + "/" + forbidden.threadKey + "/replies", {
        headers: editorHeaders, data: { body: "Should not be visible" },
      })).status()).toBe(404);
      const list = await translator.request.get(endpoint, { headers: editorHeaders });
      expect(list.ok()).toBe(true);
      const items = (await list.json()).items as Thread[];
      expect(items.map(i => i.threadKey)).toContain(own.threadKey);
      expect(items.map(i => i.threadKey)).not.toContain(forbidden.threadKey);
      expect(items.every(i => i.resourceCulture === allowed)).toBe(true);
      expect((await translator.request.get(endpoint + "/" + task.threadKey, { headers: editorHeaders })).status())
        .toBe(allowed === arabicCulture ? 200 : 404);
      if (allowed === arabicCulture) {
        const inbox = await translator.request.get("/umbraco/management/api/v1/umbfy/collaboration/inbox", { headers: editorHeaders });
        expect(inbox.ok()).toBe(true);
        expect((await inbox.json()).items).toEqual(expect.arrayContaining([expect.objectContaining({
          threadKey: task.threadKey, resourceCulture: arabicCulture,
        })]));
        await translator.goto("/umbraco/section/content/workspace/document/edit/" + key + "/" + allowed + "/view/collaboration-discussions#discussion=" + task.threadKey);
        const activity = translator.locator("umbfy-collaboration-discussions");
        await expect(activity.locator('select[aria-label="Discussion language"]')).toHaveValue(allowed);
        await expect(translator.locator("umbfy-discussion-catalog-modal").getByText("Check the translated introduction.", { exact: true })).toBeVisible();
        await capture(translator, testInfo, "language-assignee-activity");
      }
    } finally { await context.close(); }
  }
});

test("Conflict review compares another editor's saved changes without discarding the current draft", async ({ page, browser }, testInfo) => {
  test.setTimeout(180_000);
  const seed = await readSeed();
  const editor = scenarioEditor(seed, "mentions");
  const otherContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const other = await otherContext.newPage();
    await login(page);
    await openDocument(page, seed.articleKey);
    const original = await summaryField(page).inputValue();
    await login(other, { email: editor.email, password: editor.password });
    await openDocument(other, seed.articleKey);
    const header = page.locator("umbfy-collaboration-header-app");
    const trigger = header.locator("uui-button.header-trigger");
    await trigger.click();
    await header.locator('uui-button[data-view="team"]').click();
    await expect(header.getByText("CI Collaboration Editor", { exact: true }).first()).toBeVisible();
    await header.locator('uui-button[label="Close collaboration"]').click();
    const mine = "My unsaved article summary.";
    const latest = "Another editor saved this summary.";
    await summaryField(page).fill(mine);
    await summaryField(page).press("Tab");
    // Acknowledged remote presence, not a fixed delay, establishes that the server sees this draft.
    const otherHeader = other.locator("umbfy-collaboration-header-app");
    await otherHeader.locator("uui-button.header-trigger").click();
    await otherHeader.locator('uui-button[data-view="team"]').click();
    await expect(otherHeader.locator("li.row.unsaved").first()).toBeVisible({ timeout: 30_000 });
    await otherHeader.locator('uui-button[label="Close collaboration"]').click();

    // Save with the other authenticated editor via the same native Management API the workspace uses.
    const endpoint = "/umbraco/management/api/v1/document/" + seed.articleKey;
    const headers = { Authorization: "Bearer " + readRememberedBearer(other) };
    const response = await other.request.get(endpoint, { headers });
    expect(response.ok()).toBe(true);
    const document = await response.json();
    const values = document.values.map((v: { alias: string; value: unknown }) => v.alias === "summary" ? { ...v, value: latest } : v);
    const saved = await other.request.put(endpoint, { headers, data: { template: document.template, values, variants: document.variants } });
    expect(saved.ok()).toBe(true);
    // A 2xx from native save alone is insufficient: verify the changed property was persisted.
    const persisted = await other.request.get(endpoint, { headers });
    expect(persisted.ok()).toBe(true);
    expect((await persisted.json()).values.find((v: { alias: string }) => v.alias === "summary")?.value).toBe(latest);
    await expect(trigger).toHaveAttribute("label", /conflict risk/i, { timeout: 30_000 });
    await otherContext.close(); // The warning must survive the remote editor leaving.
    await expect(trigger).toHaveAttribute("label", /conflict risk/i);
    await trigger.click();
    await header.locator('uui-button[label="Review latest"]').click();

    const review = page.locator("umbfy-conflict-review-modal");
    const overlap = review.locator('[data-review-status="overlap"]').filter({ hasText: "summary" });
    await expect(overlap).toBeVisible({ timeout: 30_000 });
    await expect(overlap.getByText(original, { exact: true })).toBeVisible();
    await expect(overlap.getByText(mine, { exact: true })).toBeVisible();
    await expect(overlap.getByText(latest, { exact: true })).toBeVisible();
    await capture(page, testInfo, "conflict-review-overlap");

    // Returning and declining a destructive reload both preserve the local draft.
    await review.locator('uui-button[label="Return to editing"]').click();
    await expect(review).toHaveCount(0);
    await expect(summaryField(page)).toHaveValue(mine);
    await trigger.click();
    await header.locator('uui-button[label="Review latest"]').click();
    await expect(review.locator('[data-review-status="overlap"]')).toBeVisible();
    page.once("dialog", dialog => void dialog.dismiss());
    await review.locator('uui-button[label="Reload saved version"]').click();
    await expect(review).toBeVisible();
    await review.locator('uui-button[label="Return to editing"]').click();
    await expect(summaryField(page)).toHaveValue(mine);
  } finally {
    await otherContext.close().catch(() => undefined);
  }
});

test("Saved block discussions survive reorder and preserve orphaned history", async ({ page }, testInfo) => {
  const seed = await readSeed();
  const key = seed.collaborationBlockPage;
  if (!key) throw new Error("Missing disposable block collaboration fixture");
  await login(page);
  await openDocument(page, key);
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const path = "/umbraco/management/api/v1/umbfy/collaboration/discussions/content/" + key;
  const blockResponse = await page.request.get(path + "/blocks?alias=cards", { headers });
  expect(blockResponse.ok()).toBe(true);
  const blocks: Array<{ key: string; typeKey: string; name: string }> = await blockResponse.json();
  expect(blocks).toHaveLength(2);
  const first = blocks[0]!, second = blocks[1]!;
  expect(first.key).not.toBe(second.key);

  // Real native block action, not a programmatic mock or injected icon.
  const cards = page.locator('[data-mark="property:cards"]');
  const card = cards.locator("umb-block-list-entry").first();
  await card.hover();
  const action = card.locator('uui-button[data-mark="block-action:UMBFY.Collaboration.BlockDiscussionAction"]');
  await expect(action).toBeVisible();
  await capture(page, testInfo, "block-native-action");
  await action.click();
  const sidebar = page.locator("umbfy-property-discussion-modal");
  await expect(sidebar.locator("header.field strong")).toHaveText("Cards / " + first.name);
  await expect(sidebar.locator("select")).toHaveValue(first.key);
  await expect(sidebar.getByText("No discussions for this block.", { exact: true })).toBeVisible();
  await sidebar.locator('uui-button[label="Request change"]').click();
  const body = "Please update the first saved card.";
  await sidebar.locator('uui-textarea[label="Field discussion message"] textarea').fill(body);
  await sidebar.locator('umbfy-assignee-input uui-button[label="Add assignee"]').click();
  await chooseAssignee(page, "CI Field Editor");
  await capture(page, testInfo, "block-change-request-sidebar");
  const posted = page.waitForResponse(r => r.request().method() === "POST" && r.url().endsWith(path));
  await sidebar.locator('uui-button[label="Create field discussion"]').click();
  const result = await posted;
  expect(result.ok()).toBe(true);
  const thread = await result.json();
  expect(thread.property.target.blockKey).toBe(first.key);
  expect(thread.property.target.blockTypeKey).toBe(first.typeKey);
  await expect(sidebar.getByText(body, { exact: true })).toBeVisible();
  await capture(page, testInfo, "block-request-activity");
  await sidebar.locator('uui-button[label="Close field discussions"]').click();
  await expect(sidebar).toHaveCount(0);

  // The parent property and its sibling cannot see this discussion in their own lists.
  for (const suffix of ["?propertyAlias=cards", "?propertyAlias=cards&blockKey=" + second.key]) {
    const response = await page.request.get(path + suffix, { headers });
    expect(response.ok()).toBe(true);
    expect((await response.json()).total).toBe(0);
  }

  // A grid block can also be selected from the root field action, independent of the native preview.
  const grid = page.locator('[data-mark="property:sections"]');
  await grid.locator('uui-button[data-mark="open-property-actions"]').click();
  await grid.locator('uui-menu-item[label="Field discussions / request change"]').click();
  await expect(sidebar.locator("select option")).toHaveCount(3);
  await sidebar.locator("select").selectOption({ index: 1 });
  await expect(sidebar.locator("header.field strong")).toContainText("Sections / Block 1");
  await sidebar.locator('uui-textarea[label="Field discussion message"] textarea').fill("Grid block note");
  await capture(page, testInfo, "grid-block-note-sidebar");
  await sidebar.locator('uui-button[label="Create field discussion"]').click();
  await expect(sidebar.getByText("Grid block note", { exact: true })).toBeVisible();
  await sidebar.locator('uui-button[label="Close field discussions"]').click();

  // Persist the new ordering through the real Management API, then remove the first block.
  const endpoint = "/umbraco/management/api/v1/document/" + key;
  async function updateCards(remove: boolean) {
    const response = await page.request.get(endpoint, { headers });
    expect(response.ok()).toBe(true);
    const doc = await response.json();
    const values = doc.values.map((v: { alias: string; value: unknown }) => {
      if (v.alias !== "cards") return v;
      const value = typeof v.value === "string" ? JSON.parse(v.value) : v.value;
      if (remove) {
        value.layout["Umbraco.BlockList"] = value.layout["Umbraco.BlockList"].filter((b: { contentKey: string }) => b.contentKey !== first.key);
        value.contentData = value.contentData.filter((b: { key: string }) => b.key !== first.key);
        value.expose = value.expose.filter((b: { contentKey: string }) => b.contentKey !== first.key);
      } else {
        value.layout["Umbraco.BlockList"].reverse();
      }
      return { ...v, value: typeof v.value === "string" ? JSON.stringify(value) : value };
    });
    const saved = await page.request.put(endpoint, { headers, data: { template: doc.template, values, variants: doc.variants } });
    expect(saved.ok()).toBe(true);
  }
  await updateCards(false);
  const moved = await page.request.get(path + "/" + thread.threadKey, { headers });
  expect(moved.ok()).toBe(true);
  const movedThread = await moved.json();
  expect(movedThread.property.target.blockKey).toBe(first.key);
  expect(movedThread.property.target.blockName).toContain("Block 2");
  expect(movedThread.property.target.orphaned).toBe(false);
  await updateCards(true);
  const removed = await page.request.get(path + "/" + thread.threadKey, { headers });
  expect(removed.ok()).toBe(true);
  expect((await removed.json()).property.target.orphaned).toBe(true);
  expect((await page.request.get(path + "?propertyAlias=cards&blockKey=" + first.key, { headers })).status()).toBe(404);
  await openDocument(page, key);
  await page.getByRole("tab", { name: "Collaboration", exact: true }).click();
  const workspace = page.locator("umbfy-collaboration-discussions");
  await workspace.locator("button.thread").filter({ hasText: body }).click();
  const details = page.locator("umbfy-discussion-catalog-modal");
  await expect(details.getByText("Original block unavailable", { exact: true })).toBeVisible();
  await expect(details.locator('uui-button[label="Open block field"]')).toHaveCount(0);
  await capture(page, testInfo, "block-orphaned-history");
});

test("Editors manage personal notification preferences without losing task assignments", async ({ page, browser }, testInfo) => {
  const seed = await readSeed();
  await login(page);
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const { email, password, key: assigneeKey } = scenarioEditor(seed, "mentions");
  const editorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  const endpoint = "/umbraco/management/api/v1/umbfy/collaboration/inbox";
  try {
    const editor = await editorContext.newPage();
    await login(editor, { email, password });
    await editor.goto("/umbraco/section/content/dashboard/collaboration-discussions#inbox");
    const editorHeaders = { Authorization: "Bearer " + readRememberedBearer(editor) };
    const inbox = editor.locator("umbfy-collaboration-inbox");
    const initial = await editor.request.get(endpoint + "/preferences", { headers: editorHeaders });
    expect(initial.ok()).toBe(true);
    const original = await initial.json();
    try {
      await inbox.locator('uui-button[label="Notification preferences"]').click();
      const sidebar = editor.locator("umbfy-notification-preferences-modal");
      const mentions = sidebar.locator('uui-checkbox[label="Mentions"]');
      const replies = sidebar.locator('uui-checkbox[label="Discussion replies"]');
      const reminders = sidebar.locator('uui-checkbox[label="Task deadline reminders"]');
      await expect(mentions).toBeVisible();
      await expect(sidebar.getByText("Always on", { exact: true })).toBeVisible();
      for (const checkbox of [mentions, replies, reminders]) {
        if (await checkbox.evaluate(element => (element as HTMLElement & { checked: boolean }).checked))
          await checkbox.click();
      }
      await capture(editor, testInfo, "notification-preferences-sidebar");
      const saved = editor.waitForResponse(response => response.url().endsWith("/inbox/preferences") && response.request().method() === "PUT");
      await sidebar.locator('uui-button[label="Save preferences"]').click();
      expect((await saved).ok()).toBe(true);
      await expect(sidebar).toHaveCount(0);
      await editor.reload();
      await inbox.locator('uui-button[label="Notification preferences"]').click();
      await expect(mentions).toBeVisible();
      for (const checkbox of [mentions, replies, reminders])
        expect(await checkbox.evaluate(element => (element as HTMLElement & { checked: boolean }).checked)).toBe(false);
      await sidebar.locator('uui-button[label="Cancel preferences"]').click();
      await expect(sidebar).toHaveCount(0);

      const discussionPath = "/umbraco/management/api/v1/umbfy/collaboration/discussions/content/" + seed.articleKey;
      const note = await page.request.post(discussionPath, { headers,
        data: { body: "Muted mention in preferences test", mentionedUserKeys: [assigneeKey] } });
      expect(note.ok()).toBe(true);
      const thread = await note.json() as { threadKey: string };
      const task = await page.request.post(discussionPath + "/tasks", { headers, data: {
        title: "Task assignments remain enabled", body: "Review notification settings.", assigneeKey, priority: "normal",
        dueDate: new Date(Date.now() + 30 * 86400000).toISOString().slice(0, 10),
      } });
      expect(task.ok()).toBe(true);
      const taskKey = (await task.json()).threadKey;
      const response = await editor.request.get(endpoint, { headers: editorHeaders });
      expect(response.ok()).toBe(true);
      const notifications = (await response.json()).items as { threadKey: string; eventType: string }[];
      expect(notifications.some(item => item.threadKey === thread.threadKey)).toBe(false);
      expect(notifications).toEqual(expect.arrayContaining([expect.objectContaining({ threadKey: taskKey, eventType: "assignment" })]));
      await inbox.locator('uui-button[label="Refresh inbox"]').click();
      await expect(inbox.getByText("Task assignments remain enabled", { exact: true })).toBeVisible();
      await capture(editor, testInfo, "preferences-required-task-assignment");
    } finally {
      expect((await editor.request.put(endpoint + "/preferences", { headers: editorHeaders, data: original })).ok()).toBe(true);
    }
  } finally { await editorContext.close(); }
});


test("Hub Collaboration settings persist notification retention and open personal preferences", async ({ page }, testInfo) => {
  await login(page);
  const open = async () => {
    await page.goto("/umbraco/section/umbfy/view/configuration");
    const settings = page.locator("umbfy-hub-configuration");
    await settings.locator("button.row").filter({ hasText: "Collaboration" }).click();
    await expect(settings.locator('uui-box[headline="Notification retention"]')).toBeVisible();
    return settings;
  };
  let settings = await open();
  const retention = () => settings.locator('uui-box[headline="Notification retention"]');
  const enabled = () => retention().locator('uui-toggle[label="Automatically delete old notifications"]');
  const days = () => retention().locator('uui-input[label="Keep notifications for (days)"] input');
  const initialDays = await days().inputValue();
  const initialEnabled = await enabled().evaluate(el => (el as HTMLElement & { checked: boolean }).checked);
  const save = async () => {
    const response = page.waitForResponse(r => r.url().includes("/configuration/UMBFY.Umbraco.Collaboration") &&
      ["PUT", "POST"].includes(r.request().method()));
    await settings.locator('uui-button[label="Save configuration"]').click();
    expect((await response).ok(), "Hub configuration save").toBe(true);
    await expect(settings.locator('uui-button[label="Save configuration"]')).toBeEnabled();
  };
  try {
    if (initialEnabled) await enabled().click();
    await days().fill("180");
    await save();
    settings = await open();
    await expect(days()).toHaveValue("180");
    expect(await enabled().evaluate(el => (el as HTMLElement & { checked: boolean }).checked)).toBe(false);
    await capture(page, testInfo, "hub-notification-retention-settings");
    await settings.locator('uui-button[label="Manage notification preferences"]').click();
    const sidebar = page.locator("umbfy-notification-preferences-modal");
    await expect(sidebar.locator('uui-checkbox[label="Mentions"]')).toBeVisible();
    await expect(sidebar.getByText("Always on", { exact: true })).toBeVisible();
    await capture(page, testInfo, "hub-notification-preferences-sidebar");
    await sidebar.locator('uui-button[label="Cancel preferences"]').click();
    await expect(sidebar).toHaveCount(0);
  } finally {
    settings = await open();
    await days().fill(initialDays);
    if ((await enabled().evaluate(el => (el as HTMLElement & { checked: boolean }).checked)) !== initialEnabled)
      await enabled().click();
    await save();
  }
});


test("Opt-in edit reservations coordinate two editors without blocking the native save", async ({ page, browser }, testInfo) => {
  test.setTimeout(180_000);
  const seed = await readSeed();
  const editor = scenarioEditor(seed, "mentions");
  await login(page);
  const openSettings = async () => {
    await page.goto("/umbraco/section/umbfy/view/configuration");
    const settings = page.locator("umbfy-hub-configuration");
    await settings.locator("button.row").filter({ hasText: "Collaboration" }).click();
    await expect(settings.locator('uui-box[headline="Edit reservations"]')).toBeVisible();
    return settings;
  };
  let settings = await openSettings();
  const enabled = () => settings.locator('uui-toggle[label="Enable edit reservations"]');
  const readEnabled = () => enabled().evaluate(el => (el as HTMLElement & { checked: boolean }).checked);
  const original = await readEnabled();
  const save = async () => {
    const response = page.waitForResponse(r => r.url().includes("/configuration/UMBFY.Umbraco.Collaboration") &&
      ["PUT", "POST"].includes(r.request().method()));
    await settings.locator('uui-button[label="Save configuration"]').click();
    expect((await response).ok()).toBe(true);
    await expect(settings.locator('uui-button[label="Save configuration"]')).toBeEnabled();
  };
  const context = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const endpoint = "/umbraco/management/api/v1/umbfy/collaboration/discussions/content/" + seed.articleKey + "/reservation";
  try {
    if (!original) { await enabled().click(); await save(); }
    await settings.locator('uui-box[headline="Edit reservations"]').scrollIntoViewIfNeeded();
    await capture(page, testInfo, "hub-edit-reservation-settings");
    await openDocument(page, seed.articleKey);
    const other = await context.newPage();
    await login(other, { email: editor.email, password: editor.password });
    await openDocument(other, seed.articleKey);
    const openTeam = async (target: Page) => {
      const header = target.locator("umbfy-collaboration-header-app");
      await header.locator("uui-button.header-trigger").click();
      await header.locator('uui-button[data-view="team"]').click();
      return header.locator("umbfy-edit-reservation");
    };
    const mine = await openTeam(page);
    await expect(mine.locator('uui-button[label="Reserve editing"]')).toBeVisible({ timeout: 30_000 });
    await mine.locator('uui-button[label="Reserve editing"]').click();
    await expect(mine.getByText(/Reserved by you/)).toBeVisible({ timeout: 30_000 });
    await capture(page, testInfo, "edit-reservation-owner");

    const theirs = await openTeam(other);
    await expect(theirs.getByText(/Reserved by (?!you)/)).toBeVisible({ timeout: 30_000 });
    await expect(theirs.locator('uui-button[label="Reserve editing"]')).toHaveCount(0);
    await expect(theirs.locator('uui-button[label="Release reservation"]')).toHaveCount(0);
    await capture(other, testInfo, "edit-reservation-other-editor");

    // A competing reservation is rejected, but native content saving is unchanged.
    const otherHeaders = { Authorization: "Bearer " + readRememberedBearer(other) };
    expect((await other.request.post(endpoint, { headers: otherHeaders, data: { action: "acquire" } })).status()).toBe(409);
    const documentEndpoint = "/umbraco/management/api/v1/document/" + seed.articleKey;
    const document = await (await other.request.get(documentEndpoint, { headers: otherHeaders })).json();
    const saved = await other.request.put(documentEndpoint, { headers: otherHeaders,
      data: { template: document.template, values: document.values, variants: document.variants } });
    expect(saved.ok()).toBe(true);

    await mine.locator('uui-button[label="Release reservation"]').click();
    await expect(theirs.locator('uui-button[label="Reserve editing"]')).toBeVisible({ timeout: 30_000 });

    const variant = seed.collaborationVariant;
    if (!variant) throw new Error("Missing multilingual fixture");
    const variants = "/umbraco/management/api/v1/umbfy/collaboration/discussions/content/" + variant.key + "/reservation";
    const en = variants + "?" + new URLSearchParams({ resourceCulture: variant.englishCulture });
    const ar = variants + "?" + new URLSearchParams({ resourceCulture: variant.arabicCulture });
    expect((await page.request.get(variants, { headers })).status()).toBe(404);
    const english = scenarioEditor(seed, "english");
    const translatorContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
    try {
      const translator = await translatorContext.newPage();
      await login(translator, { email: english.email, password: english.password });
      const translatorHeaders = { Authorization: "Bearer " + readRememberedBearer(translator) };
      expect((await translator.request.get(ar, { headers: translatorHeaders })).status()).toBe(404);
      expect((await translator.request.post(ar, { headers: translatorHeaders, data: { action: "acquire" } })).status()).toBe(404);
      const englishLease = await translator.request.post(en, { headers: translatorHeaders, data: { action: "acquire" } });
      expect(englishLease.ok()).toBe(true);
      const englishId = (await englishLease.json()).reservation.reservationId;
      try {
        const arabicLease = await page.request.post(ar, { headers, data: { action: "acquire" } });
        expect(arabicLease.ok()).toBe(true);
        const arabicId = (await arabicLease.json()).reservation.reservationId;
        expect(arabicId).not.toBe(englishId);
        expect((await page.request.post(ar, { headers, data: { action: "release", reservationId: arabicId } })).ok()).toBe(true);
      } finally {
        expect((await page.request.post(en, { headers, data: { action: "release", reservationId: englishId } })).ok()).toBe(true);
      }
    } finally { await translatorContext.close(); }
  } finally {
    const response = await page.request.get(endpoint, { headers });
    if (response.ok()) {
      const lease = (await response.json()).reservation;
      if (lease?.canRelease) await page.request.post(endpoint, { headers, data: { action: "release", reservationId: lease.reservationId } });
    }
    await context.close();
    settings = await openSettings();
    if ((await readEnabled()) !== original) { await enabled().click(); await save(); }
  }
});


test("Opt-in activity history shows authorized editorial events and opens discussion sidebar", async ({ page, browser }, testInfo) => {
  test.setTimeout(180_000);
  const seed = await readSeed();
  await login(page);
  const headers = { Authorization: "Bearer " + readRememberedBearer(page) };
  const api = "/umbraco/management/api/v1/umbfy/collaboration";
  const openSettings = async () => {
    await page.goto("/umbraco/section/umbfy/view/configuration");
    const settings = page.locator("umbfy-hub-configuration");
    await settings.locator("button.row").filter({ hasText: "Collaboration" }).click();
    await expect(settings.locator('uui-box[headline="Activity history"]')).toBeVisible();
    return settings;
  };
  let settings = await openSettings();
  const enabled = () => settings.locator('uui-toggle[label="Enable activity history"]');
  const readEnabled = () => enabled().evaluate(el => (el as HTMLElement & { checked: boolean }).checked);
  const original = await readEnabled();
  const save = async () => {
    const response = page.waitForResponse(r => r.url().includes("/configuration/UMBFY.Umbraco.Collaboration") &&
      ["PUT", "POST"].includes(r.request().method()));
    await settings.locator('uui-button[label="Save configuration"]').click();
    expect((await response).ok()).toBe(true);
  };
  try {
    if (!original) {
      const disabled = await page.request.get(api + "/activity", { headers });
      expect(await disabled.json()).toEqual({ enabled: false, items: [], hasMore: false });
      await enabled().click();
      await save();
    }
    settings = await openSettings();
    expect(await readEnabled()).toBe(true);
    await settings.locator('uui-box[headline="Activity history"]').scrollIntoViewIfNeeded();
    await capture(page, testInfo, "hub-activity-history-settings");

    // The recorder reads the shared policy asynchronously; allow a complete two-second policy refresh.
    await page.waitForTimeout(3000);
    const body = "Activity history browser evidence discussion";
    const posted = await page.request.post(api + "/discussions/content/" + seed.articleKey, { headers, data: { body } });
    expect(posted.ok()).toBe(true);
    const thread = await posted.json();
    await expect.poll(async () => {
      const response = await page.request.get(api + "/activity?eventType=discussion-created&mine=true", { headers });
      if (!response.ok()) return false;
      return (await response.json()).items.some((item: { threadKey: string }) => item.threadKey === thread.threadKey);
    }, { timeout: 20_000 }).toBe(true);
    await page.goto("/umbraco/section/content/dashboard/collaboration-discussions#activity");
    const activity = page.locator("umbfy-collaboration-activity");
    await expect(activity.getByText("Activity history", { exact: true })).toBeVisible();
    await activity.getByLabel("Activity event").selectOption("discussion-created");
    const filteredResponse = page.waitForResponse(response => {
      const url = new URL(response.url());
      return response.request().method() === "GET" && url.pathname.endsWith("/collaboration/activity") &&
        url.searchParams.get("eventType") === "discussion-created" && url.searchParams.get("mine") === "true";
    });
    const mine = activity.getByRole("checkbox", { name: "My activity only" });
    await mine.check();
    const filtered = await filteredResponse;
    expect(filtered.ok(), "filtered personal activity response").toBe(true);
    expect((await filtered.json()).items.map((item: { threadKey: string }) => item.threadKey)).toContain(thread.threadKey);
    await expect(mine).toBeChecked();
    await expect(activity.getByLabel("Activity event")).toHaveValue("discussion-created");

    // Restrict the assertion and action to the exact persisted table row, not a hidden select option.
    const row = activity.locator(`uui-table-row[data-thread-key="${thread.threadKey}"][data-event-type="discussion-created"]`);
    await expect(row).toHaveCount(1);
    await expect(row.getByText("Discussion started", { exact: true })).toBeVisible();
    await capture(page, testInfo, "activity-history-dashboard");
    await row.locator('uui-button[label="View activity discussion"]').click();
    const sidebar = page.locator("umbfy-discussion-catalog-modal");
    await expect(sidebar.getByText(body, { exact: true })).toBeVisible();
    await capture(page, testInfo, "activity-history-discussion-sidebar");
    await sidebar.locator('uui-button[label="Close discussion"]').click();
    await expect(sidebar).toHaveCount(0);

    // Native invariant saves still succeed and persist while the optional recorder runs.
    const documentEndpoint = "/umbraco/management/api/v1/document/" + seed.articleKey;
    const documentResponse = await page.request.get(documentEndpoint, { headers });
    expect(documentResponse.ok()).toBe(true);
    const document = await documentResponse.json();
    const summary = "Verified native save with optional activity history enabled.";
    const values = document.values.map((v: { alias: string; value: unknown }) =>
      v.alias === "summary" ? { ...v, value: summary } : v);
    expect((await page.request.put(documentEndpoint, { headers,
      data: { template: document.template, values, variants: document.variants } })).ok()).toBe(true);
    const persisted = await page.request.get(documentEndpoint, { headers });
    expect(persisted.ok()).toBe(true);
    expect((await persisted.json()).values.find((v: { alias: string }) => v.alias === "summary")?.value).toBe(summary);
    await expect.poll(async () => {
      const response = await page.request.get(api + "/activity?eventType=saved&mine=true", { headers });
      if (!response.ok()) return false;
      return (await response.json()).items.some((item: { resourceKey: string }) => item.resourceKey === seed.articleKey);
    }, { timeout: 20_000 }).toBe(true);

    // Put the forbidden row first in the raw timeline. A language-restricted reader must still
    // receive the permitted row on page one, without a hidden-row count or resource name.
    const fixture = seed.collaborationVariant;
    if (!fixture) throw new Error("Missing disposable multilingual Collaboration fixture.");
    const variantEndpoint = api + "/discussions/content/" + fixture.key;
    const createVariant = async (culture: string) => {
      const created = await page.request.post(variantEndpoint, { headers, data: {
        body: "Activity history release validation " + culture, resourceCulture: culture,
      } });
      expect(created.ok()).toBe(true);
      return (await created.json()).threadKey as string;
    };
    const english = await createVariant(fixture.englishCulture);
    const arabic = await createVariant(fixture.arabicCulture);
    await expect.poll(async () => {
      const response = await page.request.get(api + "/activity?eventType=discussion-created&take=100", { headers });
      if (!response.ok()) return false;
      const items = (await response.json()).items;
      return items[0]?.threadKey === arabic && items[1]?.threadKey === english;
    }, { timeout: 20_000 }).toBe(true);
    const reader = scenarioEditor(seed, "english");
    const readerContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
    try {
      const restricted = await readerContext.newPage();
      await login(restricted, { email: reader.email, password: reader.password });
      const readerHeaders = { Authorization: "Bearer " + readRememberedBearer(restricted) };
      const result = await restricted.request.get(api + "/activity?eventType=discussion-created&take=1", { headers: readerHeaders });
      expect(result.ok()).toBe(true);
      expect((await result.json()).items).toEqual([expect.objectContaining({
        threadKey: english, resourceCulture: fixture.englishCulture, resourceName: "Variant document",
      })]);
      const all = await restricted.request.get(api + "/activity?eventType=discussion-created&take=100", { headers: readerHeaders });
      expect(all.ok()).toBe(true);
      expect((await all.json()).items.map((item: { threadKey: string }) => item.threadKey)).not.toContain(arabic);
      await restricted.goto("/umbraco/section/content/dashboard/collaboration-discussions#activity");
      const readerActivity = restricted.locator("umbfy-collaboration-activity");
      await expect(readerActivity.locator(`uui-table-row[data-thread-key="${english}"]`)).toBeVisible();
      await expect(readerActivity.locator(`uui-table-row[data-thread-key="${arabic}"]`)).toHaveCount(0);
      await capture(restricted, testInfo, "activity-history-restricted-language");
    } finally { await readerContext.close(); }
  } finally {
    settings = await openSettings();
    if ((await readEnabled()) !== original) { await enabled().click(); await save(); }
  }
});

test("Collaboration V2 authorization protects real HTTP mutations and recipient data", async ({ page, browser, request }, testInfo) => {
  test.setTimeout(240_000);
  const seed = await readSeed();
  const fixture = seed.collaborationVariant;
  if (!fixture) throw new Error("Missing disposable multilingual Collaboration fixture.");
  const english = scenarioEditor(seed, "english");
  const arabic = scenarioEditor(seed, "arabic");
  const api = "/umbraco/management/api/v1/umbfy/collaboration";
  const endpoint = api + "/discussions/content/" + fixture.key;
  const inbox = api + "/inbox";
  const title = "Security QA Arabic task";
  const body = "Security QA restricted task details";
  const allowedBody = "Security QA English control discussion";
  const replyBody = "Security QA original author reply";

  await login(page);
  const adminHeaders = { Authorization: "Bearer " + readRememberedBearer(page) };
  const controlResponse = await page.request.post(endpoint, { headers: adminHeaders,
    data: { body: allowedBody, resourceCulture: fixture.englishCulture } });
  expect(controlResponse.status()).toBe(200);
  const control = await controlResponse.json();
  const created = await page.request.post(endpoint + "/tasks", { headers: adminHeaders, data: {
    title, body, priority: "high", dueDate: null, assigneeKey: arabic.key, resourceCulture: fixture.arabicCulture,
  } });
  expect(created.status()).toBe(200);
  const task = await created.json();
  const resource = endpoint + "/" + task.threadKey;
  const replyResponse = await page.request.post(resource + "/replies", { headers: adminHeaders, data: { body: replyBody } });
  expect(replyResponse.status()).toBe(200);
  const reply = await replyResponse.json();
  const state = await page.request.get(resource, { headers: adminHeaders });
  expect(state.status()).toBe(200);
  const before = await state.json();
  const originalReplies = await page.request.get(resource + "/replies", { headers: adminHeaders });
  expect(originalReplies.status()).toBe(200);
  const beforeReplies = await originalReplies.json();
  expect(beforeReplies.items).toEqual([expect.objectContaining({ replyKey: reply.replyKey, body: replyBody, version: reply.version })]);
  const change = { title: "Forbidden change", priority: "low", dueDate: null, assigneeKey: english.key, version: before.version };
  const edited = { body: "Forbidden edit", version: before.version };
  const transition = { status: "resolved", version: before.version };

  // The independent API request fixture has no browser session or Authorization header.
  // Disable redirects: a login page returning 200 must never hide a missing API authorization policy.
  const probes = [
    { method: "GET", url: endpoint },
    { method: "GET", url: resource },
    { method: "GET", url: resource + "/replies" },
    { method: "GET", url: endpoint + "/languages" },
    { method: "GET", url: endpoint + "/property?alias=summary" },
    { method: "GET", url: endpoint + "/blocks?alias=summary" },
    { method: "GET", url: endpoint + "/mentions?search=CI" },
    { method: "GET", url: endpoint + "/assignees" },
    { method: "POST", url: endpoint, data: { body: "Anonymous discussion", resourceCulture: fixture.arabicCulture } },
    { method: "POST", url: endpoint + "/tasks", data: { ...change, body, resourceCulture: fixture.arabicCulture } },
    { method: "POST", url: resource + "/replies", data: { body: "Anonymous reply" } },
    { method: "PUT", url: resource, data: edited },
    { method: "PUT", url: resource + "/task", data: change },
    { method: "PUT", url: resource + "/resolution", data: { resolved: true, version: before.version } },
    { method: "PUT", url: resource + "/request-status", data: transition },
    { method: "DELETE", url: resource + "?version=" + before.version },
    { method: "PUT", url: resource + "/replies/" + reply.replyKey, data: { body: "Anonymous edit", version: reply.version } },
    { method: "DELETE", url: resource + "/replies/" + reply.replyKey + "?version=" + reply.version },
    { method: "GET", url: endpoint + "/reservation" },
    { method: "POST", url: endpoint + "/reservation?resourceCulture=" + fixture.arabicCulture, data: { action: "acquire" } },
    { method: "GET", url: inbox },
    { method: "GET", url: inbox + "/unread-count" },
    { method: "GET", url: inbox + "/preferences" },
    { method: "PUT", url: inbox + "/preferences", data: { mentions: false, replies: false, taskReminders: false } },
    { method: "GET", url: api + "/tasks" },
    { method: "GET", url: api + "/discussion-catalog" },
    { method: "GET", url: api + "/activity" },
    { method: "POST", url: "/umbraco/collaborationHub/negotiate?negotiateVersion=1" },
  ];
  for (const probe of probes) {
    const result = await request.fetch(probe.url, { method: probe.method, data: probe.data, maxRedirects: 0 });
    expect([401, 403], probe.method + " " + probe.url).toContain(result.status());
    expect(await result.text()).not.toContain(body);
  }
  const invalid = await request.get(resource, { headers: { Authorization: "Bearer invalid-test-token" }, maxRedirects: 0 });
  expect([401, 403]).toContain(invalid.status());

  const enContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  const arContext = await browser.newContext({ baseURL: process.env.UMBFY_CI_BASE_URL });
  try {
    const en = await enContext.newPage();
    const ar = await arContext.newPage();
    await login(en, { email: english.email, password: english.password });
    await login(ar, { email: arabic.email, password: arabic.password });
    const enHeaders = { Authorization: "Bearer " + readRememberedBearer(en) };
    const arHeaders = { Authorization: "Bearer " + readRememberedBearer(ar) };
    // Positive controls prevent a broken authentication setup from passing negative checks.
    const visible = await en.request.get(endpoint + "/" + control.threadKey, { headers: enHeaders });
    expect(visible.status()).toBe(200);
    expect((await visible.json()).body).toBe(allowedBody);
    const ownTask = await ar.request.get(resource, { headers: arHeaders });
    expect(ownTask.status()).toBe(200);
    expect((await ownTask.json()).task.isAssignee).toBe(true);
    const ownInbox = await ar.request.get(inbox + "?take=100", { headers: arHeaders });
    expect(ownInbox.status()).toBe(200);
    const notification = (await ownInbox.json()).items.find((item: { threadKey: string; eventType: string }) =>
      item.threadKey === task.threadKey && item.eventType === "assignment");
    expect(notification, "disposable assignee must receive the assignment").toBeTruthy();
    expect(notification.read).toBe(false);
    const inboxItem = inbox + "/" + notification.key;

    // Cross-language direct reads, person search, comment writes and task transitions must all conceal the thread.
    for (const probe of [
      { method: "GET", url: resource },
      { method: "GET", url: resource + "/replies" },
      { method: "GET", url: endpoint + "/mentions?search=CI&threadKey=" + task.threadKey },
      { method: "GET", url: endpoint + "/assignees?threadKey=" + task.threadKey },
      { method: "POST", url: resource + "/replies", data: { body: "Forbidden reply" } },
      { method: "PUT", url: resource, data: edited },
      { method: "PUT", url: resource + "/task", data: change },
      { method: "PUT", url: resource + "/request-status", data: transition },
      { method: "PUT", url: resource + "/resolution", data: { resolved: true, version: before.version } },
      { method: "DELETE", url: resource + "?version=" + before.version },
      { method: "PUT", url: resource + "/replies/" + reply.replyKey, data: { body: "Forbidden edit", version: reply.version } },
      { method: "DELETE", url: resource + "/replies/" + reply.replyKey + "?version=" + reply.version },
      { method: "PUT", url: inboxItem, data: { action: "dismiss" } },
      { method: "GET", url: inbox + "?after=" + notification.key },
    ]) {
      const result = await en.request.fetch(probe.url, { method: probe.method, data: probe.data, headers: enHeaders });
      expect(result.status(), probe.method + " " + probe.url).toBe(404);
      expect(await result.text()).not.toContain(body);
    }
    const anonymousInbox = await request.put(inboxItem, { data: { action: "dismiss" }, maxRedirects: 0 });
    expect([401, 403]).toContain(anonymousInbox.status());
    const wrongResource = api + "/discussions/content/" + seed.articleKey + "/" + task.threadKey;
    expect((await page.request.get(wrongResource, { headers: adminHeaders })).status()).toBe(404);
    expect((await page.request.put(wrongResource, { headers: adminHeaders, data: edited })).status()).toBe(404);

    // Catalogs and inbox must not reveal hidden IDs or text; the authorized control is present.
    const enCatalog = await en.request.get(api + "/discussion-catalog?kind=content&take=100", { headers: enHeaders });
    expect(enCatalog.status()).toBe(200);
    const catalogItems = (await enCatalog.json()).items;
    expect(catalogItems).toEqual(expect.arrayContaining([expect.objectContaining({ threadKey: control.threadKey })]));
    expect(catalogItems.some((item: { threadKey: string }) => item.threadKey === task.threadKey)).toBe(false);
    const enTasks = await en.request.get(api + "/tasks?scope=all&search=" + encodeURIComponent(title), { headers: enHeaders });
    expect(enTasks.status()).toBe(200);
    expect((await enTasks.json()).items).toEqual([]);
    const enInbox = await en.request.get(inbox + "?take=100", { headers: enHeaders });
    expect(enInbox.status()).toBe(200);
    expect((await enInbox.json()).items.some((item: { key: string }) => item.key === notification.key)).toBe(false);

    // Same-language access is not ownership. An assignee cannot rewrite the author's comment or resolve the task.
    for (const [url, data] of [[resource, edited], [resource + "/task", change], [resource + "/request-status", transition]] as const) {
      expect((await ar.request.put(url, { headers: arHeaders, data })).status()).toBe(409);
    }
    const unchanged = await page.request.get(resource, { headers: adminHeaders });
    expect(unchanged.status()).toBe(200);
    expect(await unchanged.json()).toEqual(before);
    const replies = await page.request.get(resource + "/replies", { headers: adminHeaders });
    expect(replies.status()).toBe(200);
    expect(await replies.json()).toEqual(beforeReplies);
    const stillUnread = await ar.request.get(inbox + "?unreadOnly=true&take=100", { headers: arHeaders });
    expect(stillUnread.status()).toBe(200);
    expect((await stillUnread.json()).items).toEqual(expect.arrayContaining([expect.objectContaining({ key: notification.key, read: false })]));

    // Authorized assignee actions succeed; the same version cannot be replayed for a different transition.
    expect((await ar.request.put(resource + "/request-status", { headers: arHeaders,
      data: { status: "in-progress", version: before.version } })).status()).toBe(204);
    expect((await ar.request.put(resource + "/request-status", { headers: arHeaders,
      data: { status: "awaiting-review", version: before.version } })).status()).toBe(409);
    const advanced = await ar.request.get(resource, { headers: arHeaders });
    expect(advanced.status()).toBe(200);
    const current = await advanced.json();
    expect(current.version).toBeGreaterThan(before.version);
    expect(current.task.status).toBe("in-progress");
    expect((await ar.request.put(inboxItem, { headers: arHeaders, data: { action: "read" } })).status()).toBe(204);
    const readInbox = await ar.request.get(inbox + "?take=100", { headers: arHeaders });
    expect(readInbox.status()).toBe(200);
    expect((await readInbox.json()).items).toEqual(expect.arrayContaining([expect.objectContaining({ key: notification.key, read: true })]));

    await en.goto("/umbraco/section/content/workspace/document/edit/" + fixture.key + "/" + fixture.englishCulture + "/view/collaboration-discussions");
    const view = en.locator("umbfy-collaboration-discussions");
    await expect(view.locator("button.thread").filter({ hasText: allowedBody })).toBeVisible();
    await expect(view.locator("button.thread").filter({ hasText: title })).toHaveCount(0);
    await expect(view.locator("button.thread").filter({ hasText: body })).toHaveCount(0);
    await capture(en, testInfo, "security-restricted-language-workspace");
  } finally {
    await enContext.close();
    await arContext.close();
  }
});
