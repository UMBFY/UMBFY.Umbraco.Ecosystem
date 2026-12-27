import { afterEach, beforeEach, describe, expect, it, vi } from "vitest";

const confirmModal = vi.fn();
vi.mock("@umbraco-cms/backoffice/modal", async (original) => ({
  ...(await original<object>()),
  umbConfirmModal: (...args: unknown[]) => confirmModal(...args),
}));

const { UmbfyEnvironmentManagerDeployElement } = await import("./deploy.element.js");

const environments = [
  { id: "local", name: "This site", type: "Local", isEnabled: true },
  { id: "live", name: "Live", type: "Production", isEnabled: true },
];

const difference = (name: string, state: string, kind = "DocumentType") => ({
  kind,
  state,
  name,
  stableKey: name,
  matchConfidence: "Key",
  fieldDifferences: [],
});

/** Answers by path; a list is answered one item per call. */
let answers: Record<string, unknown>;
let calls: Array<{ path: string; body?: Record<string, unknown> }>;

async function mount(properties: object = {}): Promise<HTMLElement & { updateComplete: Promise<unknown> }> {
  const element = new UmbfyEnvironmentManagerDeployElement();
  Object.assign(element, {
    ...properties,
    getContext: async () => ({ getOpenApiConfiguration: () => ({ token: async () => "token" }) }),
  });
  document.body.append(element);
  await settle(element);
  return element;
}

async function settle(element: HTMLElement & { updateComplete: Promise<unknown> }): Promise<void> {
  for (let i = 0; i < 10; i++) {
    await new Promise((resolve) => setTimeout(resolve, 0));
    await element.updateComplete;
  }
}

const find = <T extends Element>(element: HTMLElement, selector: string) => element.shadowRoot!.querySelector<T>(selector);
const button = (element: HTMLElement) => find<HTMLElement & { disabled: boolean }>(element, "[data-testid=em-deploy-button]");

beforeEach(() => {
  calls = [];
  answers = {
    environments: { items: environments, total: 2 },
    "deploy/pending": [],
    "deploy/preview": {
      comparisonId: "comparison",
      rule: "Confirm",
      unchangedCount: 3,
      differences: [difference("News", "Added"), difference("Old", "Removed"), difference("Twin", "Conflict")],
    },
  };
  vi.stubGlobal(
    "fetch",
    vi.fn(async (url: string, init?: RequestInit) => {
      const path = url.split("/environment-manager/")[1].split("?")[0];
      calls.push({ path, body: init?.body ? JSON.parse(init.body as string) : undefined });
      const answer = answers[path];
      return new Response(JSON.stringify(path === "deploy" ? (answer as unknown[]).shift() : answer), { status: 200 });
    }),
  );
});

afterEach(() => {
  document.body.replaceChildren();
  vi.unstubAllGlobals();
  confirmModal.mockReset();
});

describe("deploy screen", () => {
  it("compares by itself when there is only one place to deploy to", async () => {
    const element = await mount();

    expect(calls.find((c) => c.path === "deploy/preview")?.body).toEqual({
      sourceEnvironmentId: "local",
      targetEnvironmentId: "live",
    });
    expect(button(element)?.disabled).toBe(false);
  });

  it("registers this site first when nobody opened the overview yet", async () => {
    let registered = false;
    Object.defineProperty(answers, "environments", {
      get: () => ({ items: registered ? environments : environments.slice(1), total: 1 }),
    });
    Object.defineProperty(answers, "environments/ensure-local", {
      get: () => {
        registered = true;
        return environments[0];
      },
    });
    const element = await mount();

    expect(registered).toBe(true);
    expect(button(element)).not.toBeNull();
  });

  it("asks what the server wants confirmed, then deploys the same selection without the delete", async () => {
    answers.deploy = [
      { status: "ConfirmationRequired", message: "Check", reasons: ["Changes 1 item(s) on the target."] },
      { status: "Deployed", message: "Deployed, and checked on the target.", reasons: [], verification: { status: "Verified" } },
    ];
    confirmModal.mockResolvedValue(undefined);
    const element = await mount();

    button(element)!.click();
    await settle(element);

    expect(confirmModal).toHaveBeenCalledOnce();
    expect(calls.filter((c) => c.path === "deploy").map((c) => c.body)).toEqual([
      { comparisonId: "comparison", differenceKeys: ["News"], confirmed: false },
      { comparisonId: "comparison", differenceKeys: ["News"], confirmed: true },
    ]);
    expect(find(element, "[data-testid=em-deploy-outcome]")?.textContent).toContain("Deployed, and checked");
  });

  it("deploys nothing when the person says no", async () => {
    answers.deploy = [{ status: "ConfirmationRequired", message: "Check", reasons: [] }];
    confirmModal.mockRejectedValue(undefined);
    const element = await mount();

    button(element)!.click();
    await settle(element);

    expect(calls.filter((c) => c.path === "deploy")).toHaveLength(1);
    expect(button(element)?.disabled).toBe(false);
  });

  it("still shows the differences, but no way to deploy, when the target refuses deployments", async () => {
    (answers["deploy/preview"] as Record<string, unknown>).refusalReason = "Live only lets this site compare.";
    const element = await mount();

    expect(element.shadowRoot!.textContent).toContain("Live only lets this site compare.");
    expect(element.shadowRoot!.textContent).toContain("News");
    expect(button(element)?.disabled).toBe(true);
  });

  it("offers to approve what waits and to deploy what is approved", async () => {
    const pending = {
      approvalRequestId: "waiting",
      status: "Pending",
      sourceEnvironmentId: "local",
      targetEnvironmentId: "live",
      requestedBy: "editor",
      requestedUtc: "2026-12-27T10:00:00Z",
      minimumApprovals: 1,
      receivedApprovals: 0,
      destructiveAcknowledgementRequired: true,
      criticalAcknowledgementRequired: false,
      changes: ["Create News"],
    };
    answers["deploy/pending"] = [pending, { ...pending, approvalRequestId: "approved", status: "Approved" }];
    answers["approval-requests/waiting/approve"] = {};
    confirmModal.mockResolvedValue(undefined);
    const element = await mount();

    const buttons = [...element.shadowRoot!.querySelectorAll<HTMLElement>("[data-testid=em-deploy-pending] uui-button")];
    expect(buttons).toHaveLength(3);
    buttons[0].click();
    await settle(element);

    expect(calls.find((c) => c.path === "approval-requests/waiting/approve")?.body).toEqual({
      destructiveAcknowledged: true,
      criticalRiskAcknowledged: false,
    });
  });
});

describe("deploying from a tree", () => {
  const item = (more: object = {}) => ({
    item: { direction: "push", entityType: "document", key: "page", name: "this content", ...more },
  });
  const previews = () => calls.filter((c) => c.path === "deploy/preview").map((c) => c.body!);

  it("compares only the picked document, with the media it uses", async () => {
    await mount(item());
    expect(previews()).toEqual([
      {
        sourceEnvironmentId: "local",
        targetEnvironmentId: "live",
        content: { documents: ["page"], media: [], descendants: false, linkedMedia: true },
      },
    ]);
  });

  it("pulls into this site", async () => {
    await mount(item({ direction: "pull", entityType: "media" }));
    expect(previews()[0]).toMatchObject({
      sourceEnvironmentId: "live",
      targetEnvironmentId: "local",
      content: { documents: [], media: ["page"], linkedMedia: false },
    });
  });

  it("compares again with everything below it", async () => {
    const element = await mount(item());
    const below = find<HTMLInputElement>(element, ".options input[type=checkbox]")!;
    below.checked = true;
    below.dispatchEvent(new Event("change"));
    await settle(element);
    expect(previews()[1]).toMatchObject({ content: { descendants: true } });
  });

  it("takes the whole tree from the root", async () => {
    await mount(item({ entityType: "document-root", key: null }));
    expect(previews()[0].content).toMatchObject({ documents: ["00000000-0000-0000-0000-000000000000"], descendants: true });
  });

  it("shows only the picked document type", async () => {
    answers["deploy/preview"] = {
      comparisonId: "comparison",
      rule: "Direct",
      unchangedCount: 0,
      differences: [difference("documenttype:page", "Modified"), difference("documenttype:other", "Modified")],
    };
    const element = await mount(item({ entityType: "document-type" }));
    expect(previews()[0].content).toBeUndefined();
    expect([...element.shadowRoot!.querySelectorAll(".group li")]).toHaveLength(1);
  });

  it("warns about edits on the target", async () => {
    Object.assign(answers["deploy/preview"] as object, { warnings: { News: "Edited on Live since it was last deployed there." } });
    const element = await mount(item());
    expect(find(element, ".warning")?.textContent).toContain("Edited on Live");
  });
});
